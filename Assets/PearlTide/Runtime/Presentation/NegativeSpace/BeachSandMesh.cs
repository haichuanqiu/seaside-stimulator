using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // Split the original heightfield against convex prisms. Elevated sand goes under the
    // slab, low seabed stays put. Rebuilding from the source also handles overlapping cuts.
    internal sealed class BeachSandMesh
    {
        readonly MeshCollider collider;
        readonly MeshFilter filter;
        readonly Mesh original;
        Mesh preview, solid;
        readonly List<Vector3> positions=new(), normals=new();
        readonly List<Vector2> uv=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        int[] source;
        bool hasUv,hasColors;
        readonly List<Part> parts=new();
        readonly List<BeachSlope> slopes=new();
        Bounds bounds;
        const int Batch=3*128;
        Bounds[] batches;
        const float Epsilon=.00002f;

        sealed class Part
        {
            public Bounds bounds,region;
            public float floor;
            public Vector4[] planes;
            public bool[] boundary;
        }

        public BeachSandMesh(MeshCollider collider,MeshFilter filter)
        {
            this.collider=collider;
            this.filter=filter;
            original=filter.sharedMesh;
        }

        public void Begin()
        {
            parts.Clear();slopes.Clear();
            midpoints.Clear();graded.Clear();floorVertices.Clear();
        }

        public void Include(Matrix4x4 pose,DryFootprint footprint,float bottom,float lip)
        {
            if(!filter || !collider || !collider.enabled)return;
            var local=filter.transform.worldToLocalMatrix;
            var matrix=local*pose;
            float floor=local.MultiplyPoint3x4(new Vector3(0,bottom,0)).y;
            var transformPlanes=matrix.inverse.transpose;
            int before=parts.Count;
            foreach(var shape in footprint.Parts)
            {
                var box=WalkDryVolume.TransformBounds(matrix,shape.bounds);
                if(floor>=original.bounds.max.y)continue;
                var lo=box.min;var hi=box.max;
                lo.y=floor;hi.y=original.bounds.max.y;
                box.SetMinMax(lo,hi);
                var region=box;
                float pad=BeachSlope.Margin*2;
                region.Expand(new Vector3(((Vector3)local.GetRow(0)).magnitude,0,((Vector3)local.GetRow(2)).magnitude)*pad);
                if(!region.Intersects(original.bounds))continue;
                var planes=new Vector4[shape.sidePlanes.Count+1];
                planes[0]=new Vector4(0,-1,0,floor);
                for(int i=1;i<planes.Length;i++)
                {
                    var plane=transformPlanes*shape.sidePlanes[i-1];
                    planes[i]=plane/((Vector3)plane).magnitude;
                }
                parts.Add(new Part {bounds=box,region=region,planes=planes,floor=floor,boundary=shape.outerEdges});
                if(parts.Count==1)bounds=region;else bounds.Encapsulate(region);
            }
            if(parts.Count!=before)slopes.Add(new BeachSlope(pose,footprint,lip));
        }

        void Read()
        {
            source=original.triangles;
            // Reserve room for the rim before Unity fills the source prefix. Otherwise
            // the first generated vertex doubles every stream on a large island.
            int capacity=original.vertexCount+3072;
            positions.Capacity=normals.Capacity=capacity;
            if(original.HasVertexAttribute(VertexAttribute.Color))colors.Capacity=capacity;
            if(original.HasVertexAttribute(VertexAttribute.TexCoord0))uv.Capacity=capacity;
            original.GetVertices(positions);
            original.GetNormals(normals);
            original.GetColors(colors);
            original.GetUVs(0,uv);
            hasColors=colors.Count!=0;
            hasUv=uv.Count!=0;
            indices.Capacity=source.Length+3072;
            batches=new Bounds[(source.Length+Batch-1)/Batch];
            for(int i=0;i<source.Length;i+=Batch)
            {
                var box=new Bounds(positions[source[i]],Vector3.zero);
                int end=Mathf.Min(i+Batch,source.Length);
                for(int j=i+1;j<end;j++)box.Encapsulate(positions[source[j]]);
                batches[i/Batch]=box;
            }
        }

        // Reuse the immutable prefix and only append generated vertices around the cut.
        void Trim(int count)
        {
            int n=positions.Count-count;
            if(n==0)return;
            positions.RemoveRange(count,n);
            normals.RemoveRange(count,n);
            if(hasColors)colors.RemoveRange(count,n);
            if(hasUv)uv.RemoveRange(count,n);
        }

        readonly List<int> input=new(), output=new();
        public void Preview()
        {
            if(!filter)return;
            if(parts.Count==0){filter.sharedMesh=original;return;}
            if(source==null)Read();
            // A sea platform often overlaps the island bounds but only covers deep water.
            bool touches=false;
            foreach(var batch in batches)
            {
                if(!batch.Intersects(bounds))continue;
                foreach(var part in parts)
                    if(batch.Intersects(part.region)){touches=true;break;}
                if(touches)break;
            }
            if(!touches){filter.sharedMesh=original;return;}
            toWorld=filter.transform.localToWorldMatrix;
            toLocal=filter.transform.worldToLocalMatrix;
            Trim(original.vertexCount);
            indices.Clear();
            for(int start=0;start<source.Length;start+=Batch)
            {
                int end=Mathf.Min(start+Batch,source.Length);
                if(!batches[start/Batch].Intersects(bounds))
                {
                    for(int j=start;j<end;j++)indices.Add(source[j]);
                    continue;
                }
                for(int i=start;i<end;i+=3)
                {
                    int a=source[i],b=source[i+1],c=source[i+2];
                    var box=new Bounds(positions[a],Vector3.zero);
                    box.Encapsulate(positions[b]);box.Encapsulate(positions[c]);
                    if(!box.Intersects(bounds)){indices.Add(a);indices.Add(b);indices.Add(c);continue;}
                    var from=input;var to=output;
                    from.Clear();
                    Refine(a,b,c,SplitScore(a,b),SplitScore(b,c),SplitScore(c,a));
                    foreach(var part in parts)
                    {
                        if(!box.Intersects(part.bounds))continue;
                        to.Clear();
                        for(int k=0;k<from.Count;k+=3)Cut(from[k],from[k+1],from[k+2],part,to);
                        (from,to)=(to,from);
                    }
                    indices.AddRange(from);
                }
            }
            if(positions.Count==original.vertexCount){filter.sharedMesh=original;return;}
            if(!preview)preview=new Mesh {name="Shore excavation", indexFormat=IndexFormat.UInt32};
            preview.Clear();
            preview.SetVertices(positions);
            preview.SetNormals(normals);
            if(hasColors)preview.SetColors(colors);
            if(hasUv)preview.SetUVs(0,uv);
            preview.SetTriangles(indices,0,false);
            preview.bounds=original.bounds;
            filter.sharedMesh=preview;
        }

        // Each edge makes its own subdivision decision using the original surface.
        // Neighbouring triangles therefore share samples even across batch boundaries.
        readonly Dictionary<(int,int),int> midpoints=new();
        readonly Dictionary<int,int> graded=new();
        Matrix4x4 toWorld,toLocal;

        float SplitScore(int a,int b)
        {
            var u=toWorld.MultiplyPoint3x4(positions[a]);
            var v=toWorld.MultiplyPoint3x4(positions[b]);
            float size=(u-v).sqrMagnitude;
            if(size<=.20f*.20f)return 0;
            var mid=(u+v)*.5f;
            float high=Mathf.Max(u.y,v.y),half=Mathf.Sqrt(size)*.5f;
            foreach(var slope in slopes)
                if(slope.NeedsSamples(mid,high,half))return size;
            return 0;
        }

        int Midpoint(int a,int b)
        {
            var key=a<b ? (a,b) : (b,a);
            if(!midpoints.TryGetValue(key,out int i))midpoints.Add(key,i=Split(a,b,.5f));
            return i;
        }

        int Grade(int index)
        {
            if(graded.TryGetValue(index,out int result))return result;
            var p=toWorld.MultiplyPoint3x4(positions[index]);
            var n=toLocal.transpose.MultiplyVector(normals[index]).normalized;
            float lowest=p.y;
            var normal=n;
            foreach(var slope in slopes)
                if(slope.TryGrade(p,n,out var y,out var sn) && y<lowest){lowest=y;normal=sn;}
            result=index;
            if(lowest<p.y)
            {
                p.y=lowest;
                result=Copy(index,toLocal.MultiplyPoint3x4(p).y,toWorld.transpose.MultiplyVector(normal).normalized);
            }
            graded.Add(index,result);
            return result;
        }

        void Refine(int a,int b,int c,float ab,float bc,float ca,int depth=0)
        {
            if(depth>=18 || (ab==0 && bc==0 && ca==0))
            {
                input.Add(Grade(a));input.Add(Grade(b));input.Add(Grade(c));
                return;
            }
            if(bc>=ab && bc>=ca)(a,b,c,bc,ca)=(b,c,a,ca,ab);
            else if(ca>=ab && ca>=bc)(a,b,c,bc,ca)=(c,a,b,ab,bc);
            int m=Midpoint(a,b);
            float mc=SplitScore(m,c);
            Refine(a,m,c,SplitScore(a,m),mc,ca,depth+1);
            Refine(m,b,c,SplitScore(m,b),bc,mc,depth+1);
        }

        int Split(int a,int b,float t)
        {
            int id=positions.Count;
            positions.Add(Vector3.LerpUnclamped(positions[a],positions[b],t));
            normals.Add(Vector3.LerpUnclamped(normals[a],normals[b],t).normalized);
            if(hasColors)colors.Add(Color32.Lerp(colors[a],colors[b],t));
            if(hasUv)uv.Add(Vector2.LerpUnclamped(uv[a],uv[b],t));
            return id;
        }
        readonly Dictionary<(int,float),int> floorVertices=new();
        int FloorVertex(int a,float y)
        {
            if(!floorVertices.TryGetValue((a,y),out int i))floorVertices.Add((a,y),i=Copy(a,y,Vector3.up));
            return i;
        }
        int Copy(int a,float y,Vector3 normal)
        {
            var p=positions[a];p.y=y;
            positions.Add(p);normals.Add(normal);
            if(hasColors)colors.Add(colors[a]);
            if(hasUv)uv.Add(uv[a]);
            return positions.Count-1;
        }
        float Distance(Vector4 plane,int i)
        {
            var p=positions[i];
            float d=plane.x*p.x+plane.y*p.y+plane.z*p.z+plane.w;
            return Mathf.Abs(d)<Epsilon ? 0 : d;
        }

        readonly List<int> polygon=new(),inside=new(),outside=new();
        void Triangle(List<int> dest,int a,int b,int c)
        {
            if(Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]).sqrMagnitude<1e-16f)return;
            dest.Add(a);dest.Add(b);dest.Add(c);
        }
        void Fan(List<int> dest,List<int> polygon)
        {
            for(int i=2;i<polygon.Count;i++)Triangle(dest,polygon[0],polygon[i-1],polygon[i]);
        }

        void Cut(int a,int b,int c,Part part,List<int> dest)
        {
            int before=dest.Count, first=positions.Count;
            var poly=polygon;var next=inside;
            poly.Clear();poly.Add(a);poly.Add(b);poly.Add(c);
            foreach(var plane in part.planes)
            {
                int prev=poly[^1];
                float d=Distance(plane,prev);
                next.Clear();outside.Clear();
                bool anyInside=false;
                foreach(int v in poly)
                {
                    float q=Distance(plane,v);
                    if((d>0 && q<0)||(d<0 && q>0))
                    {
                        int vertex=Split(prev,v,d/(d-q));
                        next.Add(vertex);outside.Add(vertex);
                    }
                    if(q<0)anyInside=true;
                    if(q<=0)next.Add(v);
                    if(q>=0)outside.Add(v);
                    prev=v;d=q;
                }
                if(next.Count<3 || !anyInside)
                {
                    // A separating plane leaves the original triangle intact.
                    Trim(first);
                    dest.RemoveRange(before,dest.Count-before);
                    dest.Add(a);dest.Add(b);dest.Add(c);
                    return;
                }
                Fan(dest,outside);
                (poly,next)=(next,poly);
            }
            // Previously built vertical walls can be trimmed by a deeper overlapping volume.
            var n=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);
            if(Mathf.Abs(n.y)<1e-10f)return;
            next.Clear();
            for(int j=0;j<poly.Count;j++)
            {
                int u=poly[j],v=poly[(j+1)%poly.Count];
                next.Add(FloorVertex(u,part.floor));
                if(positions[u].y<=part.floor+Epsilon && positions[v].y<=part.floor+Epsilon)continue;
                for(int k=1;k<part.planes.Length;k++)
                {
                    if(part.boundary!=null && !part.boundary[k-1])continue;
                    Vector4 plane=part.planes[k];
                    if(Distance(plane,u)!=0 || Distance(plane,v)!=0)continue;
                    var inward=-(Vector3)plane;
                    int x=Copy(u,positions[u].y,inward),y=Copy(v,positions[v].y,inward);
                    int z=Copy(v,part.floor,inward),w=Copy(u,part.floor,inward);
                    Triangle(dest,x,y,z);Triangle(dest,x,z,w);
                    break;
                }
            }
            Fan(dest,next);
        }

        public void Commit()
        {
            if(!collider || !filter)return;
            if(collider.sharedMesh!=filter.sharedMesh)
            {
                collider.sharedMesh=filter.sharedMesh;
                if(filter.sharedMesh==preview)(solid,preview)=(preview,solid);
            }
            if(filter.sharedMesh!=original || source==null)return;

            // No excavation remains. Release both runtime meshes and the big CPU streams
            // after the gesture settles, not on each crossing of the shoreline.
            ReleaseMeshes();
            source=null;
            batches=null;
            positions.Clear();normals.Clear();colors.Clear();uv.Clear();indices.Clear();
            positions.Capacity=normals.Capacity=colors.Capacity=uv.Capacity=indices.Capacity=0;
        }

        public void Dispose()
        {
            if(filter)filter.sharedMesh=original;
            if(collider)collider.sharedMesh=original;
            ReleaseMeshes();
        }

        void ReleaseMeshes()
        {
            if(preview)Object.Destroy(preview);
            if(solid)Object.Destroy(solid);
            preview=solid=null;
        }
    }
}
