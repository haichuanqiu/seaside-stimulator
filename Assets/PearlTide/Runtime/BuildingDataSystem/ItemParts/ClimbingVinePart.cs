using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace PearlTide.Model.Buildings
{
    // A parent-first tree in pot space. No scene IDs, procedural leaves or physics references.
    [Preserve, ItemPartKey("climbing-vine")]
    public sealed class ClimbingVinePart : ItemPart
    {
        public enum Mode { Seed, Climb, Crown, Spread, Hang, Ground }
        public struct Sample
        {
            public int parent;
            public Vector3 point, normal;
            public Mode mode;
            public byte foliage;
            // Zero for legacy shoots. Independent of the physical clearance tier.
            public byte thinning;
            public float Strength=>1f-thinning*.01f;
        }
        public int seed;
        public List<Sample> samples=new();
        public override ItemPart Copy()
        {
            var copy=(ClimbingVinePart)base.Copy();
            copy.samples=new List<Sample>(samples);
            return copy;
        }

        // Clipping the middle leaves an independently attached shoot on the far side.
        // Parent -1 marks its first point. The original seed always stays at index zero.
        public bool Trim(Func<Vector3,bool> inside)=>TrimWeighted(p=>inside(p)?1f:0f);

        public bool TrimWeighted(Func<Vector3,float> weight,Bounds? localBrush=null)
        {
            if(samples.Count<2)return false;
            var result=new List<Sample>(samples.Count){samples[0]};
            var map=new int[samples.Count];
            for(int i=1;i<map.Length;i++)map[i]=-1;
            bool changed=false;
            int Add(Sample sample){result.Add(sample);return result.Count-1;}
            for(int i=1;i<samples.Count;i++)
            {
                var end=samples[i];
                if(end.parent<0)continue;
                int start=end.parent;
                var a=samples[start];
                int parent=map[start];
                // Clip only where this stroke exhausts the stem. Thin the
                // surviving pieces separately, including either side of a cut.
                bool inside(Vector3 point)=>weight(point)*100f>=100-end.thinning-.0001f;
                int Keep(Sample piece)
                {
                    float w=weight((result[piece.parent].point+piece.point)*.5f);
                    int reduction=Mathf.RoundToInt(w*100);
                    if(reduction>0 && piece.thinning<99)
                    {
                        piece.thinning=(byte)Mathf.Min(99,piece.thinning+reduction);
                        changed=true;
                    }
                    return Add(piece);
                }
                int Root()
                {
                    if(parent>=0)return parent;
                    a.parent=-1;
                    return map[start]=Add(a);
                }
                // A long segment can cross the brush with both ends outside.
                // Only skip it when the entire segment misses the brush bounds.
                if(localBrush.HasValue)
                {
                    var span=new Bounds(a.point,Vector3.zero);
                    span.Encapsulate(end.point);
                    if(!localBrush.Value.Intersects(span))
                    {
                        end.parent=Root();
                        map[i]=Add(end);
                        continue;
                    }
                }
                bool cut=inside(a.point);
                int steps=Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(a.point,end.point)/.055f));
                Vector3 At(float u)=>Vector3.Lerp(a.point,end.point,u);
                if(!cut)parent=Root();
                for(int j=1;j<=steps;j++)
                {
                    float u=j/(float)steps;
                    bool next=inside(At(u));
                    if(cut || next)changed=true;
                    if(next==cut)continue;
                    float lo=(j-1)/(float)steps,hi=u;
                    for(int k=0;k<7;k++)
                    {
                        float mid=(lo+hi)*.5f;
                        if(inside(At(mid))==cut)lo=mid;else hi=mid;
                    }
                    var boundary=end;
                    float pad=.0015f/Mathf.Max(.001f,Vector3.Distance(a.point,end.point));
                    boundary.point=Millimetres(At(cut?hi+pad:lo-pad));
                    boundary.parent=cut?-1:parent;
                    if(!cut)
                    {
                        if((boundary.point-result[parent].point).sqrMagnitude>.0001f)Keep(boundary);
                        parent=-1;
                    }
                    else parent=Add(boundary);
                    cut=next;
                }
                if(cut)continue;
                end.parent=parent;
                map[i]=(end.point-result[parent].point).sqrMagnitude<.0001f?parent:Keep(end);
            }
            if(!changed)return false;
            // Discard isolated roots (e.g. a cut exactly at a fork).
            var used=new bool[result.Count];
            foreach(var s in result)if(s.parent>=0)used[s.parent]=true;
            var indices=new int[result.Count];
            int kept=0;
            for(int i=0;i<result.Count;i++)
            {
                var s=result[i];
                if(i>0 && s.parent<0 && !used[i])continue;
                if(s.parent>=0)s.parent=indices[s.parent];
                indices[i]=kept;
                result[kept++]=s;
            }
            if(kept==1)kept=0;
            result.RemoveRange(kept,result.Count-kept);
            samples=result;
            return true;
        }

        public override void Validate(ItemNode item,BuildingDocument document)
        {
            for(int i=0;i<samples.Count;i++)
            {
                var s=samples[i];
                if((i==0 ? s.parent!=-1 || s.mode!=Mode.Seed : s.parent< -1 || s.parent>=i || s.mode==Mode.Seed) ||
                   (uint)s.mode>(uint)Mode.Ground || s.foliage>6 || s.thinning>99 || !(s.point.sqrMagnitude<1000000f) ||
                   !(Mathf.Abs(s.normal.sqrMagnitude-1)<.03f))
                    throw new InvalidOperationException("藤蔓采样数据无效");
            }
        }

        // Quantise once, before both rendering and saving. Renormalising on load would
        // round a component differently on the next save.
        public static Vector3 Millimetres(Vector3 p)=>new Vector3(
            Mathf.Round(p.x*1000),Mathf.Round(p.y*1000),Mathf.Round(p.z*1000))*.001f;
        public static Vector3 Direction(Vector3 n)=>new Vector3(Pack(n.x)-127,Pack(n.y)-127,Pack(n.z)-127)/127f;
        static int Pack(float n)=>Mathf.RoundToInt(Mathf.Clamp(n,-1,1)*127)+127;
        // V2 stores the distance back to the parent (0 = detached). Most
        // links fit one byte even on a long vine. Only distant forks pay
        // for a wider link, and only outlying points need wide millimetres.
        const string PathVersion="2:";
        const int WideLink=64,WidePoint=128,Stride=11;
        string Compact()
        {
            using var stream=new System.IO.MemoryStream(samples.Count*Stride);
            using var writer=new System.IO.BinaryWriter(stream);
            for(int i=0;i<samples.Count;i++)
            {
                var s=samples[i];
                int link=s.parent<0?0:i-s.parent;
                int x=Mathf.RoundToInt(s.point.x*1000),y=Mathf.RoundToInt(s.point.y*1000),z=Mathf.RoundToInt(s.point.z*1000);
                bool wide=x!=(short)x || y!=(short)y || z!=(short)z;
                writer.Write((byte)((int)s.mode|(s.foliage<<3)|(link>255?WideLink:0)|(wide?WidePoint:0)));
                if(link>255)writer.Write(link);else writer.Write((byte)link);
                if(wide){writer.Write(x);writer.Write(y);writer.Write(z);}
                else{writer.Write((short)x);writer.Write((short)y);writer.Write((short)z);}
                writer.Write((byte)Pack(s.normal.x));
                writer.Write((byte)Pack(s.normal.y));
                writer.Write((byte)Pack(s.normal.z));
            }
            return PathVersion+Convert.ToBase64String(stream.GetBuffer(),0,(int)stream.Length);
        }

        void Unpack(string encoded)
        {
            if(!encoded.StartsWith(PathVersion,StringComparison.Ordinal))
            {
                UnpackLegacy(encoded);
                return;
            }
            var bytes=Convert.FromBase64String(encoded.Substring(PathVersion.Length));
            using var stream=new System.IO.MemoryStream(bytes,false);
            using var reader=new System.IO.BinaryReader(stream);
            samples.Clear();
            while(stream.Position<stream.Length)
            {
                int tag=reader.ReadByte();
                bool wide=(tag&WidePoint)!=0,distant=(tag&WideLink)!=0;
                int remaining=Stride-1+(wide?6:0)+(distant?3:0);
                if(stream.Length-stream.Position<remaining)throw new JsonSerializationException("藤蔓采样数据不完整");
                int link=distant?reader.ReadInt32():reader.ReadByte();
                if((uint)link>(uint)samples.Count)throw new JsonSerializationException("藤蔓分枝位置无效");
                int Take()=>wide?reader.ReadInt32():reader.ReadInt16();
                samples.Add(new Sample{parent=link==0?-1:samples.Count-link,mode=(Mode)(tag&7),foliage=(byte)((tag>>3)&7),
                    point=new Vector3(Take(),Take(),Take())*.001f,
                    normal=new Vector3(reader.ReadByte()-127,reader.ReadByte()-127,reader.ReadByte()-127)/127f});
            }
        }

        void UnpackLegacy(string encoded)
        {
            const int legacyCount=1023;
            if(encoded.Length>4*((legacyCount*Stride+2)/3))throw new JsonSerializationException("藤蔓数据过长");
            var bytes=Convert.FromBase64String(encoded);
            if(bytes.Length%Stride!=0 || bytes.Length>legacyCount*Stride)throw new JsonSerializationException("藤蔓采样数据无效");
            int cursor=0;
            int Take()=>bytes[cursor++]|(bytes[cursor++]<<8);
            samples.Clear();
            while(cursor<bytes.Length)
            {
                int head=Take();
                samples.Add(new Sample{parent=(head&1023)-1,mode=(Mode)((head>>10)&7),foliage=(byte)(head>>13),
                    point=new Vector3((short)Take(),(short)Take(),(short)Take())*.001f,
                    normal=new Vector3(bytes[cursor++]-127,bytes[cursor++]-127,bytes[cursor++]-127)/127f});
            }
        }
        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("seed");writer.WriteValue(seed);
            if(samples.Exists(s=>s.thinning!=0))
            {
                var thinning=new byte[samples.Count];
                for(int i=0;i<thinning.Length;i++)thinning[i]=samples[i].thinning;
                writer.WritePropertyName("thin");writer.WriteValue(Convert.ToBase64String(thinning));
            }
            writer.WritePropertyName("path");
            writer.WriteValue(Compact());
        }
        public override void Read(JObject data)
        {
            Fields(data,"seed","path","thin");
            seed=(int)data["seed"];
            ReadPath(data);
            if(data["thin"]==null)return;
            string encoded=(string)data["thin"];
            if(encoded==null || encoded.Length!=4*((samples.Count+2)/3))
                throw new JsonSerializationException("藤蔓浓度记录长度无效");
            var bytes=Convert.FromBase64String(encoded);
            if(bytes.Length!=samples.Count)throw new JsonSerializationException("藤蔓浓度记录数量无效");
            for(int i=0;i<bytes.Length;i++)
            {
                var s=samples[i];s.thinning=bytes[i];samples[i]=s;
            }
        }
        void ReadPath(JObject data)
        {
            if(data["path"]?.Type==JTokenType.String){Unpack((string)data["path"]);return;}
            if(data["path"] is not JArray a || a.Count%5!=0)
                throw new JsonSerializationException("藤蔓采样数据无效");
            samples.Clear();
            for(int i=0;i<a.Count;i+=5)
            {
                int bits=(int)a[i+4];
                samples.Add(new Sample{parent=(int)a[i],mode=(Mode)((bits>>24)&7),foliage=(byte)(bits>>27),
                    point=new Vector3((int)a[i+1],(int)a[i+2],(int)a[i+3])*.001f,
                    normal=new Vector3((bits&255)-127,((bits>>8)&255)-127,((bits>>16)&255)-127)/127f});
            }
        }
    }
}
