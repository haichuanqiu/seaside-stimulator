using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation.BuildingGeometry;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierWindow : MonoBehaviour, IBuildingItemViewPart
    {
        public Material glass,frame;
        static readonly PlatformOutline DefaultShape=PlatformOutline.Triangle();
        PlatformOutline current,committed;
        Vector2[] outline;
        Vector2[][] bands;
        Mesh pane;
        MeshCollider paneCollider;
        internal const float FrameWidth=.095f;
        const float FrameDepth=.22f;
        Mesh frameMesh;
        MeshCollider frameCollider;
        Vector3 frameScale;
        internal Vector2[] Outline=>outline ?? new[]{new Vector2(-1.6f,-1),new Vector2(1.6f,-1),new Vector2(0,1)};
        internal Vector2[][] Bands=>bands ??= HorizontalBands(Outline.ToList());
        void Awake()
        {
            pane=new Mesh{name="Bezier window glass"};
            gameObject.AddComponent<MeshFilter>().sharedMesh=pane;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=glass;
            paneCollider=gameObject.AddComponent<MeshCollider>();
            var rim=new GameObject("Window frame");
            rim.transform.SetParent(transform,false);
            frameMesh=new Mesh{name="Constant-width window frame"};
            rim.AddComponent<MeshFilter>().sharedMesh=frameMesh;
            rim.AddComponent<MeshRenderer>().sharedMaterial=frame;
            frameCollider=rim.AddComponent<MeshCollider>();
            Apply(null);
        }
        public void ApplyItem(ItemNode item)=>Apply(item.Get<OutlinePart>()?.shape);
        internal void Apply(PlatformOutline shape,bool preview=false)
        {
            shape??=DefaultShape;
            if(!pane)return;
            if(PlatformOutline.SameShape(current,shape))
            {
                RefreshFrame();
                if(!preview && !PlatformOutline.SameShape(committed,shape))CommitGeometry(shape);
                return;
            }
            current=shape.Copy();
            var points=shape.WindowPoints();
            var outline=points.ToArray();
            var bands=HorizontalBands(points);
            var vertices=new List<Vector3>();var triangles=new List<int>();
            foreach(var band in bands)
            {
                int n=vertices.Count;
                foreach(var p in band)vertices.Add(p);
                if(band[0]!=band[1])triangles.AddRange(new[]{n,n+1,n+2});
                if(band[2]!=band[3])triangles.AddRange(new[]{n+1,n+3,n+2});
            }
            int frontCount=vertices.Count;
            vertices.AddRange(vertices.ToArray());
            var back=triangles.ToArray();
            for(int i=0;i<back.Length;i+=3)triangles.AddRange(new[]{frontCount+back[i+2],frontCount+back[i+1],frontCount+back[i]});
            paneCollider.sharedMesh=null;
            pane.Clear();pane.SetVertices(vertices);pane.SetTriangles(triangles,0);pane.RecalculateNormals();
            paneCollider.sharedMesh=pane;
            visualOutline=outline;
            visualBands=bands;
            RefreshFrame(true);
            if(!preview && !PlatformOutline.SameShape(committed,shape))CommitGeometry(shape);
        }
        Vector2[] visualOutline;
        Vector2[][] visualBands;

        void LateUpdate()=>RefreshFrame();
        internal void RefreshFrame(bool force=false)
        {
            if(!frameMesh || visualOutline==null)return;
            var scale=transform.lossyScale;
            scale=new Vector3(Mathf.Max(.001f,Mathf.Abs(scale.x)),Mathf.Max(.001f,Mathf.Abs(scale.y)),
                Mathf.Max(.001f,Mathf.Abs(scale.z)));
            if(!force && scale==frameScale)return;
            frameScale=scale;
            var path=new Path64(visualOutline.Select(p=>GeometryMath.Point(new Vector2(p.x*scale.x,p.y*scale.y))));
            if(!Clipper.IsPositive(path))path.Reverse();
            var center=new Paths64{path};
            double halfWidth=FrameWidth*.5*GeometryMath.Scale;
            var outer=Clipper.InflatePaths(center,halfWidth,JoinType.Round,EndType.Polygon,arcTolerance:GeometryMath.Scale*.002);
            var inner=Clipper.InflatePaths(center,-halfWidth,JoinType.Round,EndType.Polygon,arcTolerance:GeometryMath.Scale*.002);
            var ring=Clipper.Difference(outer,inner,FillRule.NonZero);
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            float halfDepth=FrameDepth*.5f/scale.z;
            int Add(Point64 p,float depth)
            {
                var v=GeometryMath.Vector(p);
                uv.Add(v);
                vertices.Add(new Vector3(v.x/scale.x,v.y/scale.y,depth));
                return vertices.Count-1;
            }
            foreach(var triangle in GeometryMath.Triangulate(new PolygonSet2D(ring)))
            {
                if(!Clipper.IsPositive(triangle))triangle.Reverse();
                indices.Add(Add(triangle[0],halfDepth));
                indices.Add(Add(triangle[1],halfDepth));
                indices.Add(Add(triangle[2],halfDepth));
                indices.Add(Add(triangle[2],-halfDepth));
                indices.Add(Add(triangle[1],-halfDepth));
                indices.Add(Add(triangle[0],-halfDepth));
            }
            foreach(var loop in ring)
                for(int i=0;i<loop.Count;i++)
                {
                    var a=loop[i];var b=loop[(i+1)%loop.Count];
                    int first=Add(a,-halfDepth);
                    Add(b,-halfDepth);Add(b,halfDepth);Add(a,halfDepth);
                    indices.AddRange(new[]{first,first+1,first+2,first,first+2,first+3});
                }
            frameCollider.sharedMesh=null;
            frameMesh.Clear();
            frameMesh.SetVertices(vertices);frameMesh.SetUVs(0,uv);frameMesh.SetTriangles(indices,0);
            frameMesh.RecalculateNormals();
            if(indices.Count>0)frameCollider.sharedMesh=frameMesh;
        }
        void CommitGeometry(PlatformOutline shape)
        {
            committed=shape.Copy();
            outline=visualOutline;
            bands=visualBands;
            var cutter=GetComponent<RuntimeNegativeSpace>();
            var bounds=pane.bounds;
            cutter.volume.center=bounds.center;
            cutter.volume.size=new Vector3(bounds.size.x,bounds.size.y,cutter.volume.size.z);
            cutter.RefreshTarget();
            GetComponentInParent<HouseRoomConnectivity>()?.OpeningsChanged();
        }

        // Pair crossings in each horizontal strip so concave outlines can produce several panes per strip.
        static Vector2[][] HorizontalBands(List<Vector2> points)
        {
            var levels=points.Select(p=>p.y).Distinct().OrderBy(y=>y).ToArray();
            var result=new List<Vector2[]>();
            var crossings=new List<(float bottom,float top)>();
            for(int j=1;j<levels.Length;j++)
            {
                float low=levels[j-1],high=levels[j];
                crossings.Clear();
                for(int i=0;i<points.Count;i++)
                {
                    var a=points[i];var b=points[(i+1)%points.Count];
                    if(Mathf.Min(a.y,b.y)>low || Mathf.Max(a.y,b.y)<high)continue;
                    float X(float y)=>Mathf.Lerp(a.x,b.x,(y-a.y)/(b.y-a.y));
                    crossings.Add((X(low),X(high)));
                }
                crossings.Sort((a,b)=>(a.bottom+a.top).CompareTo(b.bottom+b.top));
                for(int i=1;i<crossings.Count;i+=2)
                {
                    var l=crossings[i-1];var r=crossings[i];
                    result.Add(new[]{new Vector2(l.bottom,low),new Vector2(r.bottom,low),new Vector2(l.top,high),new Vector2(r.top,high)});
                }
            }
            return result.ToArray();
        }
        void OnDestroy()
        {
            if(pane)BuildingGeometry.MeshBuilder.Release(pane);
            if(frameMesh)BuildingGeometry.MeshBuilder.Release(frameMesh);
        }
    }
}
