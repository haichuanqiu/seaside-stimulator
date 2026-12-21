using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using static UnityEngine.Mathf;

namespace CoralBayNext.Presentation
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

        public void ApplyItem(ItemNode node)
        {
            var part=node.RequirePart<FurniturePathPart>();
            if(!generated && part.width==FurniturePathPart.DefaultWidth && PlatformOutline.SameShape(part.shape,DefaultPath))return;
            Build(part.shape,part.width);
        }

        public void WriteMesh(Mesh target,PlatformOutline path,float width)
        {
            new Builder(path,width).Make(target,sofa);
        }

        public void Build(PlatformOutline path,float width)
        {
            if(generated && width==lastWidth && PlatformOutline.SameShape(lastPath,path))return;
            if(!generated)generated=new Mesh { name="Furniture path",hideFlags=HideFlags.DontSave };
            var collider=GetComponent<MeshCollider>();
            collider.sharedMesh=null;
            WriteMesh(generated,path,width);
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
                int count=soft?16:8;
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
                        float angle=2*PI*(j+.5f)/count;
                        float Profile(float v)=>Sign(v)*Pow(Abs(v),soft?.54f:.16f);
                        float y=ry*k*Profile(Cos(angle)),side=rz*k*Profile(Sin(angle));
                        vertices.Add(At(d+rake*y,height+y,z+side+lean*y));
                        uv.Add(new Vector2(d,j/(float)count));
                        int a=start+row*count+j,b=start+row*count+(j+1)%count;
                        if(row==0)continue;
                        tri.Add(a-count);tri.Add(b-count);tri.Add(b);
                        tri.Add(a-count);tri.Add(b);tri.Add(a);
                    }
                }
                int last=vertices.Count-count;
                for(int j=1;j<count-1;j++)
                {
                    tri.Add(start);tri.Add(start+j+1);tri.Add(start+j);
                    tri.Add(last);tri.Add(last+j);tri.Add(last+j+1);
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
                }

                if(!sofa)
                {
                    int slats=Max(4,RoundToInt(half*2/.125f));
                    float step=half*2/slats;
                    for(int j=0;j<slats;j++)
                        Sweep(j%2,0,length,.75f,-half+(j+.5f)*step,.029f,(step-.007f)*.5f);
                }
                else
                {
                    Sweep(0,0,length,.303f,0,.026f,half-.019f);
                    Sweep(0,0,length,.82f,half-.008f,.034f,.027f);
                    Sweep(0,0,length,.55f,half-.053f,.02f,.023f);
                    for(int i=1;i<corners.Count;i++)Upholster(corners[i-1],corners[i]);
                }

                mesh.Clear();
                mesh.indexFormat=vertices.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0,uv);
                mesh.subMeshCount=sofa?4:2;
                for(int i=0;i<mesh.subMeshCount;i++)mesh.SetTriangles(faces[i],i,false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            void Upholster(float from,float to)
            {
                // Share one broad seat and back cushion per two to three people.
                float z=half-.191f;
                var stations=new List<float>{from};
                var run=new List<float>{0};
                void Append(float d)
                {
                    run.Add(run[^1]+Vector3.Distance(At(stations[^1],0,z),At(d,0,z)));
                    stations.Add(d);
                }
                foreach(float d in distance)if(d>from && d<to)Append(d);
                Append(to);
                float Station(float ratio)
                {
                    float value=run[^1]*ratio;
                    int i=run.BinarySearch(value);
                    if(i>=0)return stations[i];
                    i=~i;
                    return Lerp(stations[i-1],stations[i],InverseLerp(run[i-1],run[i],value));
                }
                const float moduleLength=1.65f;
                int modules=Max(1,RoundToInt(Max(to-from,run[^1])/moduleLength));
                float step=(to-from)/modules;
                for(int i=0;i<modules;i++)
                {
                    Sweep(1,from+i*step+.006f,from+(i+1)*step-.006f,.4f,-.036f,.078f,half-.042f,true);
                    float a=Station(i/(float)modules),b=Station((i+1f)/modules);
                    float h=.257f+.012f*Sin(i*4.27f);
                    Sweep(i%3==1?3:2,a+.008f,b-.008f,.455f+h,z,h,.094f,true,.215f);
                }
            }
        }
    }
}
