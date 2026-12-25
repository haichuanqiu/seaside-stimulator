using System.Collections.Generic;
using PearlTide.Model.Buildings;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Sample=PearlTide.Model.Buildings.ClimbingVinePart.Sample;

namespace PearlTide.Presentation
{
    // One double-sided coloured mesh. Density and every bract are derived locally
    // from the saved scaffold. No GameObjects, physics or random state per flower.
    internal sealed partial class VineCanopy
    {
        readonly List<Sample> previous=new();
        internal IReadOnlyList<Sample> Samples=>previous;
        int previousSeed;
        bool Matches(ClimbingVinePart data)
        {
            if(data.seed!=previousSeed || previous.Count!=data.samples.Count)return false;
            for(int i=0;i<previous.Count;i++)
            {
                var a=previous[i];var b=data.samples[i];
                if(a.parent!=b.parent || a.point!=b.point || a.normal!=b.normal || a.foliage!=b.foliage || a.mode!=b.mode || a.thinning!=b.thinning)return false;
            }
            return true;
        }

        // One scratch builder for normal scene loads, one for interactive edits.
        // Never wait on the worker from the main thread. A superseding brush
        // stroke can abandon a build without touching the currently drawn mesh.
        static readonly VineGeometry immediate=new(), background=new();
        static readonly SemaphoreSlim available=new(1,1);

        internal void Render(ClimbingVinePart data,Mesh mesh,VineStroke stroke)
        {
            if(Matches(data))return;
            immediate.Build(data,stroke?.Slots,data.seed==previousSeed?layout:null,default);
            Upload(immediate,data,mesh,stroke);
        }

        internal async Task RenderAsync(ClimbingVinePart snapshot,Mesh mesh,VineStroke stroke,CancellationToken token)
        {
            var before=snapshot.seed==previousSeed?layout:null;
            await available.WaitAsync(token);
            try
            {
                await Task.Run(()=>background.Build(snapshot,stroke.Slots,before,token),token);
                token.ThrowIfCancellationRequested();
                Upload(background,snapshot,mesh,stroke);
            }
            finally{available.Release();}
        }

        void Upload(VineGeometry geometry,ClimbingVinePart data,Mesh mesh,VineStroke stroke)
        {
            geometry.Upload(mesh,stemLevels);
            SetStemMesh(mesh);
            BindTiles(geometry,stroke);
            previous.Clear();previous.AddRange(data.samples);previousSeed=data.seed;
        }
    }

    internal sealed partial class VineGeometry
    {
        // One interleaved stream avoids repacking five Unity mesh channels
        // and recomputing the same bounds on the frame the stroke lands.
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct CanopyVertex
        {
            public Vector3 position,normal;
            public Color32 color;
            public Vector4 detail,collapse;
            public Color32 endNormal,endColor;
        }
        static readonly VertexAttributeDescriptor[] layout={
            new(VertexAttribute.Position),
            new(VertexAttribute.Normal),
            new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
            new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
            new(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4),
            new(VertexAttribute.TexCoord2,VertexAttributeFormat.UNorm8,4),
            new(VertexAttribute.TexCoord3,VertexAttributeFormat.UNorm8,4)
        };
        CanopyVertex[] vertices=new CanopyVertex[512];
        int vertexCount;
        Bounds bounds;
        // The low two bits are tissue type. Higher bits select a temporary
        // brush transform, so no additional vertex stream is needed.
        int slot;
        readonly List<int> triangles=new();
        readonly Dictionary<Vector3Int,int> buckets=new();
        int[] links,children;
        uint state;
        float Unit()
        {
            state^=state<<13;state^=state>>17;state^=state<<5;
            return (state&0xffffff)/16777216f;
        }
        int Vertex(Vector3 p,Vector3 n,Color32 c,float x=0,float y=0,float flex=0,float tissue=0)
        {
            if(vertexCount==vertices.Length)System.Array.Resize(ref vertices,vertexCount*2);
            vertices[vertexCount]=new CanopyVertex{position=p,normal=n,color=c,detail=new Vector4(x,y,flex,tissue+4*slot)};
            if(vertexCount==0)bounds=new Bounds(p,Vector3.zero);
            else bounds.Encapsulate(p);
            return vertexCount++;
        }
        void Face(int a,int b,int c)
        {
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
        }
        static Vector3 Side(Vector3 n)=>Vector3.Cross(n,Mathf.Abs(n.y)>.87f?Vector3.right:Vector3.up).normalized;
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt(p*2);
        int Density(List<Sample> tree,int index)
        {
            var s=tree[index];var center=Cell(s.point);
            int count=0;
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
            {
                if(!buckets.TryGetValue(center+new Vector3Int(x,y,z),out int j))continue;
                for(;j>=0;j=links[j])
                {
                    var other=tree[j];
                    if((other.point-s.point).sqrMagnitude<.245f && Vector3.Dot(s.normal,other.normal)>-.3f)
                        if(++count>=16)return count; // density is saturated
                }
            }
            return count;
        }
        void ResetBuffers()
        {
            vertexCount=0;triangles.Clear();bounds=default;
            BeginPetals();
        }

        internal void Build(ClimbingVinePart data,int[] slots,Dictionary<Vector3Int,Spray[]> previous,CancellationToken token)
        {
            ResetBuffers();
            BeginTiles();
            buckets.Clear();
            var tree=data.samples;
            // Reuse the builder across plants and strokes. All three arrays
            // are scratch data, so growing them doesn't require a copy.
            if(links==null || links.Length<tree.Count)
            {
                int size=Mathf.NextPowerOfTwo(Mathf.Max(64,tree.Count));
                links=new int[size];
                children=new int[size];
                wood=new Joint[size];
            }
            else System.Array.Clear(children,0,tree.Count);
            for(int i=0;i<tree.Count;i++)
            {
                var s=tree[i];
                if(s.parent>=0)children[s.parent]++;
                var cell=Cell(s.point);
                links[i]=buckets.TryGetValue(cell,out var head)?head:-1;
                buckets[cell]=i;
            }
            slot=0;
            PrepareStems(tree);
            distant.AddRange(triangles); // the small foot at the pot is shared
            for(int i=1;i<tree.Count;i++)
            {
                token.ThrowIfCancellationRequested();
                var end=tree[i];
                if(end.parent<0)continue;
                int branch=slots?[i]??0;
                int spans=Sweep(tree,i,slots?[end.parent]??0,branch);
                if(end.foliage==0)continue;
                PrepareSpray(tree,i,spans,branch,data.seed);
            }
            BuildTiles(previous,token);
            PackLevels();
            bounds.Expand(.04f);
        }

        void PrepareSpray(List<Sample> tree,int i,int spans,int branch,int seed)
        {
            var end=tree[i];
            var a=tree[end.parent].point;
            var b=end.point;
            float weight=end.Strength;
            slot=branch==0?0:branch+1;
            state=unchecked((uint)(seed ^ Mathf.RoundToInt(b.x*1000)*73856093 ^
                Mathf.RoundToInt(b.y*1000)*19349663 ^ Mathf.RoundToInt(b.z*1000)*83492791))|1u;
            var n=end.normal.normalized;
            float dense=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3,16,Density(tree,i)));
            // Older upright stems near the pot stay woody. Trailing and
            // horizontal shoots can still flower at ground level.
            float light=Mathf.SmoothStep(.28f,1,Mathf.InverseLerp(.45f,2.65f,b.y));
            if(Mathf.Abs(n.y)>.62f || end.mode==ClimbingVinePart.Mode.Hang)light=1;
            float capacity=ClimbingVine.Reach(end.foliage);
            bool lip=end.mode==ClimbingVinePart.Mode.Crown;
            bool exposed=lip || end.mode==ClimbingVinePart.Mode.Spread ||
                (end.mode==ClimbingVinePart.Mode.Climb && Mathf.Abs(Vector3.Dot((b-a).normalized,n))>.8f);
            var bow=Vector3.zero;
            if(exposed && capacity>.09f && (b-a).sqrMagnitude>.012f)
            {
                // Keep the two basal leaves in the checked crown envelope.
                var side=Vector3.Cross(n,b-a);
                if(side.sqrMagnitude<.0001f)side=Side(n);
                else side.Normalize();
                float lift=Mathf.Min(.037f,capacity*.16f);
                bow=(n+side*(Mathf.Sin(b.y*10+b.x*3+b.z*7)*.96f))*lift;
                var mid=(a+b)*.5f+bow;
                var foot=OnStem(spans,.5f);
                int stalk=Vertex(foot,n,Ink(0x5a4924));
                Vertex(mid-side*.003f,n,Ink(0x668332));
                Vertex(mid+side*.003f,n,Ink(0x668332));
                Face(stalk,stalk+1,stalk+2);
                Pinch(stalk,stalk+3,mid);
                float size=Mathf.Min(capacity*.39f,.052f+.062f*weight);
                var along=Vector3.Cross(n,side);
                Blade(mid,(side+n*.58f+along*.24f).normalized,along,(n+side).normalized,
                    size,Ink(0x358346),size*.06f,true);
                Blade(mid,(-side+n*.62f-along*.44f).normalized,-along,(n-side).normalized,
                    size*.85f,Ink(0x66a337),size*.05f,true);
            }
            float reach=Mathf.Min(capacity,Mathf.Lerp(.093f,.325f,dense)*(.61f+.52f*Unit())*light);
            // Leave a small rosette along sparse shoots, even near the pot.
            // The saved clearance always takes priority over leaf size.
            reach=Mathf.Min(capacity,Mathf.Lerp(Mathf.Max(.031f,reach*.16f),reach,weight));
            float flush=Mathf.PerlinNoise(b.x*1.73f+b.y*1.22f,b.z*1.61f-b.y*.76f);
            float bloom=Mathf.Clamp01((.32f+dense*.58f+(flush-.5f)*1.65f)*light+(children[i]==0?.31f:0));
            bloom*=Mathf.Sqrt(weight);
            if(lip)reach=Mathf.Min(capacity,Mathf.Max(reach,.034f+.077f*weight));
            if(!lip && weight<.25f && (state&1023)>4096*weight)return;
            if(!lip && dense>.72f && children[i]==1 && Unit()<.31f)return;
            int steps=Mathf.Clamp(Mathf.CeilToInt((a-b).magnitude/.32f),1,5);
            var spray=new Spray{a=a,b=b,n=n,bow=bow,capacity=capacity,reach=reach,bloom=bloom,
                steps=steps,slot=slot,random=state};
            QueueSpray(spray);
            for(int j=0;j<steps;j++)
            {
                var c=spray.Center(j,out float u,out float r);
                Stalk(OnStem(spans,u),c,n,r);
            }
        }

        // A change of trunk thickness moves this end of the stalk, not the
        // flower cluster at the other end. Keep it with the woody skeleton.
        void Stalk(Vector3 attachment,Vector3 c,Vector3 n,float r)
        {
            var x=Side(n);
            float flex=r*.044f;
            // The midrib supports the outer sprays. Its base shares the
            // climbing stem's zero wind weight.
            float w=Mathf.Min(.005f,r*.062f);
            int baseIndex=Vertex(attachment-x*w,n,Ink(0x59402a));
            Vertex(attachment+x*w,n,Ink(0x694028));
            Vertex(c+x*w*.65f,n,Ink(0x68812c),0,0,flex*.45f);
            Vertex(c-x*w*.65f,n,Ink(0x496124),0,0,flex*.45f);
            Face(baseIndex,baseIndex+1,baseIndex+2);Face(baseIndex,baseIndex+2,baseIndex+3);
            Merge(baseIndex,attachment,EncodeNormal(n),vertices[baseIndex].color);
            Merge(baseIndex+1,attachment,EncodeNormal(n),vertices[baseIndex+1].color);
            Merge(baseIndex+2,c,EncodeNormal(n),vertices[baseIndex+2].color);
            Merge(baseIndex+3,c,EncodeNormal(n),vertices[baseIndex+3].color);
        }

        void GenerateSpray(Spray spray)
        {
            slot=spray.slot;
            state=spray.random;
            for(int j=0;j<spray.steps;j++)
            {
                var c=spray.Center(j,out _,out float r);
                Flush(c,spray.n,r,spray.bloom);
            }
        }

        // A spray is rooted on the checked branch. The outermost points stay
        // inside its free crown sphere, including the small wind excursion.
        void Flush(Vector3 c,Vector3 n,float r,float bloom)
        {
            var x=Side(n);var y=Vector3.Cross(n,x);
            float angle=Unit()*6.283185f;
            float warmth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.73f,
                Mathf.PerlinNoise(c.x*.89f+c.z*.48f+8,c.y*1.1f-c.z*.62f+3)));
            float flex=r*.044f;
            // Lower foliage shields the branch. The tips fan out past the inflorescence.
            int leaves=r<.075f?3:r<.15f?4:6;
            for(int j=0;j<leaves;j++)
            {
                // Alternate along the shoot, with a slow turn about its axis.
                float t=angle+j*2.86f+(Unit()-.5f)*.52f;
                var radial=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                var side=Vector3.Cross(n,radial);
                float u=j/(float)leaves;
                var start=c-n*r*(.73f-.70f*u);
                float rise=.18f+.49f*u+Unit()*.22f;
                var dir=(radial+n*rise-Vector3.up*.14f).normalized;
                var normal=(Vector3.Cross(dir,side)+n*.35f+Vector3.up*.46f).normalized;
                var mid=Color32.Lerp(Ink(0x084433),Ink(0x91ba39),Mathf.Clamp01(.07f+u*.34f+Unit()*.48f+dir.y*.16f));
                Blade(start,dir,side,normal,r*(.67f+.245f*Unit()),mid,flex*(.28f+.65f*u));
            }

            if(slot!=0)slot++;
            float bloomLoad=Mathf.Clamp01(bloom*1.32f+Unit()*.42f-.21f);
            int buds=Mathf.RoundToInt(bloomLoad*(r<.07f?2:r<.14f?4:r<.21f?6:9));
            if(bloom<.15f && Unit()>bloom*3)buds=0;
            // Leave small sprays intact. Space the flared flowers over the
            // same hemisphere, without enlarging them after thinning.
            int heads=buds<=3?buds:Mathf.RoundToInt(buds*.7f);
            for(int j=0;j<heads;j++)
            {
                float t=angle+j*2.399963f+Unit()*.36f;
                var radial=x*Mathf.Cos(t)+y*Mathf.Sin(t);
                var side=Vector3.Cross(n,radial);
                float h=1-.99f*(j+.23f*Unit())/heads;
                var d=radial*Mathf.Sqrt(1-h*h)+n*h;
                // Outward-facing cups, with a little lift towards the sun.
                var facing=(d+n*.18f+Vector3.up*(.26f+.17f*radial.x)).normalized;
                var axis=Vector3.Cross(facing,side).normalized;
                side=Vector3.Cross(axis,facing);
                // Bracts share a maturity, but the three tubes open in sequence.
                float age=Unit();
                float size=r*(.37f+.138f*age)*(buds<4?1.05f:1);
                var throat=c+d*r*(.34f+.12f*Unit());
                float travel=flex*(.79f+.21f*Unit());
                int stalk=Vertex(c,n,Ink(0x505830),0,0,flex*.45f);
                Vertex(throat-side*size*.14f,d,Ink(0x901648),0,0,travel*.68f);
                Vertex(throat+side*size*.14f,d,Ink(0xb32156),0,0,travel*.68f);
                Face(stalk,stalk+1,stalk+2);
                Pinch(stalk,stalk+3,throat);

                float shade=Unit()*.29f+h*.32f+d.y*.20f+.34f*age;
                var cool=Color32.Lerp(Ink(0x85034c),Ink(0xff42bb),shade);
                var warm=Color32.Lerp(Ink(0xa70446),Ink(0xff717c),shade);
                var rose=Color32.Lerp(cool,warm,.08f+warmth*.68f);
                rose.a=(byte)(142+113*h); // skylight available to the outer sprays
                float turn=Unit()*6.283185f;
                for(int k=0;k<3;k++)
                {
                    float phase=turn+k*2.094395f+.1f*(k-1)*(1-age);
                    var spoke=side*Mathf.Cos(phase)+axis*Mathf.Sin(phase);
                    var across=Vector3.Cross(facing,spoke);
                    float lift=.31f+1.09f*(1-age)+.51f*Unit();
                    var dir=(spoke+facing*lift).normalized;
                    var normal=(Vector3.Cross(dir,across)+facing*.42f+d*.18f).normalized;
                    var pigment=Color32.Lerp(rose,Ink(0xffb4cd),Unit()*.21f);
                    float len=size*(.85f+.15f*Unit());
                    petalRoots[k]=vertexCount;
                    Bract(throat,dir,across,normal,len,pigment,travel);
                    petalTips[k]=vertexCount-1;
                    if(len>.035f)
                    {
                        float stage=age-.29f*k;
                        Floret(throat,facing,spoke,across,len,travel,stage);
                    }
                }
                MergeHead(throat,facing,rose);
            }
            if(slot!=0)slot--;
        }

        // Use a central crease instead of a planar diamond. Each lobe has a
        // broad shoulder, a rolled lip and a tapered point. Normals blend
        // into the parent spray so the whole cluster lights as a volume.
        void Blade(Vector3 start,Vector3 dir,Vector3 side,Vector3 normal,float length,
                          Color32 pigment,float travel,bool basal=false)
        {
            const float kind=1;
            int first=vertexCount;
            // The oriented side follows the spray, independent of the
            // art-directed lighting normal. Let the distal third droop.
            var fold=Vector3.Cross(dir,side).normalized;
            side=Vector3.Cross(fold,dir);
            // Reserve part of the existing clearance for a short petiole.
            if(length>.066f)
            {
                var petioleEnd=start+(dir*.135f+fold*.027f)*length;
                var w=side*(length*.016f);
                int stem=Vertex(start,normal,Ink(0x4d6921),0,0,travel*.34f);
                Vertex(petioleEnd-w,normal,Ink(0x82a739),0,0,travel*.34f);
                Vertex(petioleEnd+w,normal,Ink(0x82a739),0,0,travel*.34f);
                Face(stem,stem+1,stem+2);
                start=petioleEnd;
                length*=.86f;
            }
            var span=side*(length*.285f);
            var ridge=start+(dir*.49f+fold*.145f)*length;
            var shoulder=start+(dir*.33f+fold*.125f)*length;
            var lip=start+(dir*.644f+fold*.096f)*length;
            var end=start+(dir*.96f-fold*.18f+side*(.075f*dir.y))*length;
            var root=Ink(0x315925);
            var tip=Color32.Lerp(pigment,Ink(0xb8d752),.22f);
            var left=(normal-side*.31f).normalized;var right=(normal+side*.31f).normalized;
            var tipNormal=(normal+dir*.61f).normalized;
            int a=Vertex(start,(normal-dir*.49f).normalized,root,0,0,travel*.34f,kind);
            // Small leaves are below the scale at which a second fold reads.
            if(length<.048f)
            {
                Vertex(ridge-span,left,pigment,-1,.49f,travel*.76f,kind);
                Vertex(ridge+span,right,pigment,1,.49f,travel*.76f,kind);
                Vertex(end,tipNormal,tip,0,1,travel,kind);
                Face(a,a+1,a+3);Face(a,a+3,a+2);
                MergeBlade(first,a,start,dir,span,end,normal,pigment,length,basal);
                return;
            }
            Vertex(shoulder-span*.96f,left,pigment,-1,.33f,travel*.72f,kind);
            Vertex(shoulder+span,right,pigment,1,.33f,travel*.72f,kind);
            Vertex(ridge+fold*(length*.047f),normal,pigment,0,.49f,travel*.76f,kind);
            Vertex(lip-span*.88f,(left+dir*.31f).normalized,pigment,-.88f,.644f,travel*.96f,kind);
            Vertex(lip+span*.81f,(right+dir*.31f).normalized,pigment,.81f,.644f,travel*.96f,kind);
            Vertex(end,tipNormal,tip,0,1,travel,kind);
            Face(a,a+1,a+3);Face(a,a+3,a+2);
            Face(a+1,a+4,a+3);Face(a+3,a+5,a+2);
            Face(a+4,a+6,a+3);Face(a+3,a+6,a+5);
            MergeBlade(first,a,start,dir,span,end,normal,pigment,length,basal);
        }

        // A dark, slender tube rises along each bract. A closed bud
        // and an open cream-coloured mouth share the same narrow base.
        void Floret(Vector3 p,Vector3 n,Vector3 spoke,Vector3 across,float size,float flex,float stage)
        {
            float age=Mathf.Clamp01(stage+.37f);
            var axis=(n+spoke*(.21f+.23f*age)).normalized;
            var tip=p+axis*(size*(.36f+.26f*age));
            var x=Vector3.Cross(across,axis);
            float radius=size*.034f;
            var dye=Color32.Lerp(Ink(0x6b1640),Ink(0xa93e55),age);
            // Fine tubes taper into the throat. Drop the tube at distance,
            // retaining a tiny cream pentagon only for open flowers.
            void Tri(List<int> indices,int i,int j,int k)
            {
                indices.Add(i);indices.Add(j);indices.Add(k);
            }
            int a=Vertex(p,n,Ink(0x702445),0,0,flex*.68f,3);
            Vertex(tip+x*radius,axis,dye,0,0,flex*.88f,3);
            Vertex(tip+(across*.87f-x*.5f)*radius,axis,dye,0,0,flex*.88f,3);
            Vertex(tip-(across*.87f+x*.5f)*radius,axis,dye,0,0,flex*.88f,3);
            Tri(fine,a,a+1,a+2);Tri(fine,a,a+2,a+3);Tri(fine,a,a+3,a+1);
            Tri(medium,a,a+1,a+2);Tri(medium,a,a+2,a+3);Tri(medium,a,a+3,a+1);
            for(int i=a;i<a+4;i++)vertices[i].collapse=new Vector4(tip.x,tip.y,tip.z,-2);
            if(stage<.33f)
            {
                Tri(fine,a+1,a+2,a+3);
                Tri(medium,a+1,a+2,a+3);
                return;
            }
            var center=tip+axis*(size*.008f);
            int hub=Vertex(center,axis,Ink(0xc4832e),0,0,flex*.88f,3);
            float opening=Mathf.Lerp(.52f,1,Mathf.InverseLerp(.33f,.64f,stage));
            for(int j=0;j<10;j++)
            {
                float angle=.62831853f*j;
                var v=x*Mathf.Cos(angle)+across*Mathf.Sin(angle);
                bool peak=(j&1)==0;
                var lip=v*((peak?.099f:.078f)*opening)+axis*(peak?.046f:.033f);
                Vertex(center+lip*size,(axis+.42f*v).normalized,Ink(peak?0xfffdeb:0xffebac),0,1,flex*.88f,3);
                if(!peak)
                {
                    var neighbor=vertices[vertexCount-2].position;
                    vertices[vertexCount-1].collapse=new Vector4(neighbor.x,neighbor.y,neighbor.z,-1);
                }
                Tri(fine,hub,hub+1+j,hub+1+(j+1)%10);
                if(peak)Tri(medium,hub,hub+1+j,hub+1+(j+2)%10);
            }
            Tri(coarse,hub+1,hub+3,hub+5);
            Tri(coarse,hub+1,hub+5,hub+7);
            Tri(coarse,hub+1,hub+7,hub+9);
            // The open mouth settles into its pentagon before contracting.
            var flat=center+axis*(size*.046f);
            var mouthNormal=EncodeNormal(axis);
            Merge(hub,flat,mouthNormal,Ink(0xffedbb));
            for(int i=hub+1;i<vertexCount;i+=2)
                Merge(i,flat,mouthNormal,Ink(0xffedbb));
        }
    }
}
