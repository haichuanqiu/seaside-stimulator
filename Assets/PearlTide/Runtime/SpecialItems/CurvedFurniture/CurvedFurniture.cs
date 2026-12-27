using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PearlTide.Presentation
{
    // All pieces share a distance-parameterized spine, including the miter at a sharp knot.
    public sealed class CurvedFurniture : MonoBehaviour, IBuildingItemViewPart
    {
        public bool sofa;
        public float EditHeight => sofa ? .475f : .785f;
        Mesh generated;
        PlatformOutline lastPath;
        float lastWidth;

        static readonly PlatformOutline DefaultPath=PlatformOutline.OpenPath();
        readonly List<CurveSeat> seats=new();
        Vector2 seatScale;

        void Start()=>RefreshSeats();

        // A resize can change capacity without changing the local mesh.
        void RefreshSeats()
        {
            if(!sofa || !Application.isPlaying || seatScale==CurrentScale)return;
            ArrangeSeats(new Builder(lastPath ?? DefaultPath,lastPath==null ? FurniturePathPart.DefaultWidth : lastWidth));
        }

        Vector2 CurrentScale=>new(transform.lossyScale.x,transform.lossyScale.z);

        void ArrangeSeats(Builder geometry)
        {
            seatScale=CurrentScale;
            int count=0;
            foreach(var pose in geometry.Places(transform))
            {
                if(count==seats.Count)
                {
                    var spot=new GameObject("Sofa seat "+(count+1));
                    spot.transform.SetParent(transform,false);
                    seats.Add(spot.AddComponent<CurveSeat>());
                }
                var seat=seats[count++];
                seat.number=count;
                seat.transform.SetLocalPositionAndRotation(pose.position,pose.rotation);
                seat.gameObject.SetActive(true);
            }
            for(int i=count;i<seats.Count;i++)seats[i].gameObject.SetActive(false);
        }

        public void ApplyItem(ItemNode node)
        {
            var part=node.RequirePart<FurniturePathPart>();
            if(!generated && part.width==FurniturePathPart.DefaultWidth && PlatformOutline.SameShape(part.shape,DefaultPath))
            {
                RefreshSeats();
                return;
            }
            Build(part.shape,part.width);
        }

        public void WriteMesh(Mesh target,PlatformOutline path,float width)
        {
            new Builder(path,width).Make(target,sofa);
        }

        public void Build(PlatformOutline path,float width)
        {
            if(generated && width==lastWidth && PlatformOutline.SameShape(lastPath,path))
            {
                RefreshSeats();
                return;
            }
            if(!generated)generated=new Mesh { name="Furniture path",hideFlags=HideFlags.DontSave };
            var collider=GetComponent<MeshCollider>();
            collider.sharedMesh=null;
            var geometry=new Builder(path,width);
            geometry.Make(generated,sofa);
            if(sofa && Application.isPlaying)ArrangeSeats(geometry);
            GetComponent<MeshFilter>().sharedMesh=generated;
            collider.sharedMesh=generated;
            lastWidth=width;
            lastPath=path.Copy();
        }

        void OnDestroy()
        {
            if(!generated)return;
            if(Application.isPlaying)Destroy(generated);else DestroyImmediate(generated);
        }

        sealed class Builder
        {
            readonly List<Vector3> vertices=new();
            readonly List<Vector2> uv=new();
            readonly List<int>[] faces={new(),new(),new(),new()};
            readonly List<Vector3> spine=new(), across=new();
            readonly List<float> distance=new(), corners=new();
            readonly float half, length;
            readonly List<(float from,float to,float backFrom,float backTo,int index)> cushions=new();
            const float BackRadius=.094f;
            float BackLine=>half-.191f;

            public Builder(PlatformOutline path,float width)
            {
                half=width*.5f;
                corners.Add(0);
                for(int s=0;s<path.SpanCount(0);s++)
                {
                    var knot=path.At(0,s);
                    int count=knot.straightToNext ? 1 : PlatformOutline.Samples;
                    for(int i=0;i<count;i++)
                    {
                        Add(path.Evaluate(0,s,i/(float)count));
                        if(i==0 && s>0 && knot.corner)corners.Add(distance[^1]);
                    }
                }
                Add(path.sides[0][^1].point);
                length=distance[^1];
                corners.Add(length);
                void Add(Vector2 p)
                {
                    var v=new Vector3(p.x,0,p.y);
                    float step=spine.Count==0?0:Vector3.Distance(v,spine[^1]);
                    if(spine.Count>0 && step<.0001f)return;
                    spine.Add(v);
                    distance.Add(distance.Count==0?0:distance[^1]+step);
                }
                for(int i=0;i<spine.Count;i++)
                {
                    var a=(spine[i]-spine[Max(0,i-1)]).normalized;
                    var b=(spine[Min(i+1,spine.Count-1)]-spine[i]).normalized;
                    var bisector=(a+b).normalized;
                    across.Add(Vector3.Cross(bisector,Vector3.up)/Max(.55f,Vector3.Dot(bisector,i==0?b:a)));
                }
            }

            Vector3 At(float d,float h,float z)
            {
                int i=distance.BinarySearch(Clamp(d,0,length));
                if(i<0)i=~i;
                i=Clamp(i,1,spine.Count-1);
                float t=InverseLerp(distance[i-1],distance[i],d);
                return Vector3.Lerp(spine[i-1],spine[i],t)+Vector3.up*h+Vector3.Lerp(across[i-1],across[i],t)*z;
            }

            // Sweep a rounded profile between two stations. Soft ends give each cushion a crown.
            void Sweep(int material,float from,float to,float height,float z,float ry,float rz,
                bool soft=false,float lean=0,float rake=0)
            {
                if(to-from<.001f)return;
                var tri=faces[material];
                // Insert a welt at the front of each seat and the crest of each back.
                // It follows the same stations and end taper as its cushion.
                int count=soft?18:8;
                int welt=material==1?12:16;
                float end=soft?Min(.066f,(to-from)*.21f):0;
                var stations=new List<float>{from};
                if(soft){stations.Add(from+end*.23f);stations.Add(from+end);}
                foreach(float d in distance)if(d>from+end+.001f && d<to-end-.001f)stations.Add(d);
                if(soft){float mid=(from+to)*.5f;if(!stations.Exists(d=>Abs(d-mid)<.001f))stations.Add(mid);stations.Add(to-end);stations.Add(to-end*.23f);stations.Sort();}
                stations.Add(to);
                int start=vertices.Count;
                for(int row=0;row<stations.Count;row++)
                {
                    float d=stations[row],t=(d-from)/(to-from);
                    float edge=Min(d-from,to-d);
                    float k=!soft?1:edge<end*.1f?.71f:edge<end*.6f?.9f:1f+.045f*Sin(PI*t);
                    for(int j=0;j<count;j++)
                    {
                        int sample=soft && j>=welt+2?j-2:j;
                        float angle=2*PI*(sample+.5f)/(soft?16:8);
                        float Profile(float v)=>Sign(v)*Pow(Abs(v),soft?.54f:.16f);
                        float y=ry*k*Profile(Cos(angle)),side=rz*k*Profile(Sin(angle));
                        if(soft && (j==welt || j==welt+1))
                        {
                            float offset=(j==welt?-1:1)*.006f;
                            if(material==1){side=-(rz+.004f)*k;y=offset*k;}
                            else {y=(ry+.004f)*k;side=offset*k;}
                        }
                        vertices.Add(At(d+rake*y,height+y,z+side+lean*y));
                        uv.Add(new Vector2(d,j/(float)count));
                        int a=start+row*count+j,b=start+row*count+(j+1)%count;
                        if(row==0)continue;
                        var strip=soft && j==welt ? faces[material==1?2:1] : tri;
                        strip.Add(a-count);strip.Add(b-count);strip.Add(b);
                        strip.Add(a-count);strip.Add(b);strip.Add(a);
                    }
                }
                // Separate end grain from the lengthwise normals. On a long
                // straight section an averaged end normal shades the whole plank.
                int last=vertices.Count-count;
                for(int capIndex=0;capIndex<2;capIndex++)
                {
                    int cap=vertices.Count;
                    int source=capIndex==0?start:last;
                    for(int j=0;j<count;j++)
                    {
                        vertices.Add(vertices[source+j]);
                        uv.Add(uv[source+j]);
                    }
                    for(int j=1;j<count-1;j++)
                    {
                        tri.Add(cap);
                        tri.Add(cap+j+1-capIndex);
                        tri.Add(cap+j+capIndex);
                    }
                }
            }

            void LayoutCushions()
            {
                if(cushions.Count!=0)return;
                for(int i=1;i<corners.Count;i++)
                    DivideRun(corners[i-1],corners[i]);
            }

            // Map a station between two measurements of the same sampled curve.
            static float RemapStation(List<float> source,List<float> target,float value)
            {
                int i=source.BinarySearch(value);
                if(i>=0)return target[i];
                i=Clamp(~i,1,source.Count-1);
                return Lerp(target[i-1],target[i],InverseLerp(source[i-1],source[i],value));
            }

            public IEnumerable<Pose> Places(Transform model)
            {
                LayoutCushions();
                var used=new List<Vector3>();
                var metres=new List<float>(spine.Count){0};
                for(int i=1;i<spine.Count;i++)
                    metres.Add(metres[^1]+model.TransformVector(spine[i]-spine[i-1]).magnitude);
                foreach(var pad in cushions)
                {
                    // Seat and back seams can differ on bends. Use their shared span,
                    // reserving extra leg room only at actual corners.
                    float a=Max(pad.from,pad.backFrom);
                    float b=Min(pad.to,pad.backTo);
                    if(pad.from>0 && corners.BinarySearch(pad.from)>=0)a+=half*.65f;
                    if(pad.to<length && corners.BinarySearch(pad.to)>=0)b-=half*.65f;
                    if(b<=a)continue;
                    float start=RemapStation(distance,metres,a),end=RemapStation(distance,metres,b);
                    float span=end-start;
                    if(span<.43f)continue;
                    int count=Max(1,FloorToInt(span/.67f));
                    for(int j=0;j<count;j++)
                    {
                        float d=RemapStation(metres,distance,Lerp(start,end,(j+.5f)/count));
                        var tangent=model.TransformVector(At(Min(b,d+.15f),0,0)-At(Max(a,d-.15f),0,0));
                        if(tangent.sqrMagnitude<.00001f)continue;
                        var forward=Vector3.Cross(model.up,tangent).normalized;
                        var acrossPad=At(d,0,1)-At(d,0,0);
                        float depthScale=model.TransformVector(acrossPad).magnitude;
                        if(depthScale<.0001f)continue;
                        float seatDepth=half+BackLine-BackRadius;
                        var hip=At(d,.478f,-half+Min(.35f/depthScale,seatDepth*.65f));
                        var worldHip=model.TransformPoint(hip);
                        var knees=worldHip+forward*.35f;
                        bool clear=true;
                        foreach(var other in used)
                            if((other-worldHip).sqrMagnitude<.49f*.49f ||
                               (other-knees).sqrMagnitude<.44f*.44f){clear=false;break;}
                        if(!clear)continue;
                        used.Add(worldHip);used.Add(knees);
                        yield return new Pose(hip,Quaternion.Inverse(model.rotation)*Quaternion.LookRotation(forward,model.up));
                    }
                }
            }

            public void Make(Mesh mesh,bool sofa)
            {
                float baseY=sofa?.275f:.685f;
                float inset=Min(.115f,length*.18f);
                foreach(int sign in new[]{-1,1})
                    Sweep(0,0,length,baseY,sign*(half-.073f),.048f,.035f);
                int bays=Max(1,CeilToInt((length-2*inset)/1.5f));
                for(int i=0;i<=bays;i++)
                {
                    float d=Lerp(inset,length-inset,i/(float)bays);
                    float rake=i==0?.09f:i==bays?-.09f:0;
                    foreach(int sign in new[]{-1,1})
                        Sweep(0,d-.035f,d+.035f,baseY*.51f,sign*(half-.078f),baseY*.515f,.035f,
                            rake:rake,lean:-sign*.105f);
                    if(sofa)Sweep(0,d-.024f,d+.024f,.545f,half-.055f,.286f,.024f,lean:.17f);
                    else Sweep(1,d-.028f,d+.028f,.247f,0,.029f,half-.038f);
                }

                if(!sofa)
                {
                    Sweep(0,inset,length-inset,.257f,0,.032f,.031f);
                    foreach(int side in new[]{-1,1})
                        Sweep(1,0,length,.637f,side*(half-.073f),.009f,.036f);
                    int slats=Max(4,RoundToInt(half*2/.125f));
                    float step=half*2/slats;
                    for(int j=0;j<slats;j++)
                        Sweep(j%2,0,length,.75f,-half+(j+.5f)*step,.029f,(step-.007f)*.5f);
                }
                else
                {
                    Sweep(0,0,length,.303f,0,.026f,half-.019f);
                    Sweep(0,0,length,.82f,half-.008f,.034f,.027f);
                    Sweep(0,0,length,.47f,half-.068f,.022f,.023f);
                    int rods=Max(1,RoundToInt((length-2*inset)/.096f));
                    for(int i=1;i<rods;i++)
                    {
                        float d=Lerp(inset,length-inset,i/(float)rods);
                        Sweep(0,d-.009f,d+.009f,.645f,half-.038f,.173f,.009f,lean:.17f);
                    }
                    LayoutCushions();
                    foreach(var pad in cushions)
                    {
                        Sweep(1,pad.from+.006f,pad.to-.006f,.4f,-.036f,.078f,half-.042f,true);
                        float h=.257f+.012f*Sin(pad.index*4.27f);
                        Sweep(pad.index%3==1?3:2,pad.backFrom+.008f,pad.backTo-.008f,.455f+h,BackLine,h,BackRadius,true,.215f);
                    }
                }

                mesh.Clear();
                mesh.indexFormat=vertices.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                // MetricTimber reads plank seams from TEXCOORD3. Without it Unity
                // can feed the distance UVs into the seam mask beyond metre one.
                mesh.SetUVs(3,new Vector2[vertices.Count]);
                mesh.subMeshCount=sofa?4:2;
                for(int i=0;i<mesh.subMeshCount;i++)mesh.SetTriangles(faces[i],i,false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            void DivideRun(float from,float to)
            {
                // Share one broad seat and back cushion per two to three people.
                float z=BackLine;
                var stations=new List<float>{from};
                var run=new List<float>{0};
                void Append(float d)
                {
                    run.Add(run[^1]+Vector3.Distance(At(stations[^1],0,z),At(d,0,z)));
                    stations.Add(d);
                }
                foreach(float d in distance)if(d>from && d<to)Append(d);
                Append(to);
                float Station(float ratio)=>RemapStation(run,stations,run[^1]*ratio);
                const float moduleLength=1.65f;
                int modules=Max(1,RoundToInt(Max(to-from,run[^1])/moduleLength));
                float step=(to-from)/modules;
                for(int i=0;i<modules;i++)
                {
                    float a=Station(i/(float)modules),b=Station((i+1f)/modules);
                    cushions.Add((from+i*step,i==modules-1?to:from+(i+1)*step,a,b,i));
                }
            }
        }
    }
}
