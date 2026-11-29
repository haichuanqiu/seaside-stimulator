using System.Collections.Generic;
using System.Linq;
using Clipper2Lib;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Pool meshes and water queries share a footprint in prefab-local metres.
    public sealed class CurvedPool : MonoBehaviour
    {
        internal static readonly Vector3 OutlineSize=new Vector3(6,1,4.5f);
        internal static readonly Vector3 OutlineOrigin=Vector3.up*.1f;
        public Transform Frame {get;private set;}
        public List<Vector2> Opening {get;private set;}
        Paths64 basin;
        MeshFilter floor,wall,water;
        Path64 last;
        RuntimeNegativeSpace cutter;
        Vector3 initialSize,initialCenter;
        readonly List<Mesh> meshes=new();
        void Awake()=>EnsureParts();
        void EnsureParts()
        {
            if(Frame)return;
            var frame=new GameObject("Pool outline");Frame=frame.transform;Frame.SetParent(transform,false);
            Frame.localScale=OutlineSize;Frame.localPosition=OutlineOrigin;
            cutter=GetComponent<RuntimeNegativeSpace>();initialCenter=cutter.volume.center; initialSize=cutter.volume.size;
            var walk=GetComponentInChildren<WalkWater>();walk.pool=this;
            floor=Part("Pool floor",true); wall=Part("Pool wall",true);water=Part("Pool water",false);
        }
        MeshFilter Part(string source,bool solid)
        {
            var preview=new GameObject("Curved "+source);preview.transform.SetParent(transform,false);
            var renderer=preview.AddComponent<MeshRenderer>();
            foreach(var filter in GetComponentsInChildren<MeshFilter>().Where(f=>f.name==source))
            {
                var original=filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterials=original.sharedMaterials;original.enabled=false;
                if(filter.TryGetComponent<Collider>(out var col)) col.enabled=false;
            }
            if(solid)preview.AddComponent<MeshCollider>();
            return preview.AddComponent<MeshFilter>();
        }
        internal void Apply(PlatformOutline shape)
        {
            EnsureParts();
            var points=shape==null ? PlatformOutline.Rectangle().sides.Select(s=>s[0].point) : shape.Sample();
            var path=RuntimeCutSurface.Path(points.Select(p=>Vector2.Scale(p,new Vector2(6,4.5f))).ToList());
            if(last!=null && last.SequenceEqual(path))return;
            var outer=Clipper.Union(new Paths64{path},FillRule.NonZero);
            basin=Clipper.InflatePaths(outer,-25000,JoinType.Miter,EndType.Polygon);
            var ring=Clipper.Difference(outer,basin,FillRule.NonZero);
            ClearMeshes();
            Set(floor,outer,-1.325f,-.975f);Set(wall,ring,-1.2f,.6f);Set(water,basin,.5f,.54f);
            last=path;
            // End the cut 5 cm inside the outer rim, including around edited bends.
            var box=cutter.volume;
            var inset=Clipper.InflatePaths(outer,-5000,JoinType.Miter,EndType.Polygon);
            var cut=inset.Count==1?inset[0]:path;
            var toVolume=box.transform.worldToLocalMatrix*transform.localToWorldMatrix;
            Opening=cut.Select(p=>(Vector2)toVolume.MultiplyPoint3x4(
                new Vector3((float)(p.X/100000d),0,(float)(p.Y/100000d)))).ToList();
            var b=new Bounds(new Vector3(Opening[0].x,Opening[0].y,initialCenter.z),Vector3.zero);
            foreach(var v in Opening)b.Encapsulate(new Vector3(v.x,v.y,initialCenter.z));
            box.center=b.center;box.size=new Vector3(b.size.x,b.size.y,initialSize.z);
            cutter.RefreshTarget();
        }
        internal IEnumerable<Vector3> OpeningWorld()
        {
            foreach(var v in Opening)yield return cutter.volume.transform.TransformPoint(new Vector3(v.x,v.y,initialCenter.z));
        }
        void Set(MeshFilter filter,Paths64 path,float min,float max)
        {
            var mesh=RuntimeCutSurface.Extrude(path,min,max,CutAxis.Y,Vector3.up,filter.name);
            filter.sharedMesh=mesh;meshes.Add(mesh);
            if(filter.TryGetComponent<MeshCollider>(out var col)){col.sharedMesh=null;if(mesh.vertexCount>0)col.sharedMesh=mesh;}
        }
        internal bool Contains(Vector3 world)
        {
            var p=transform.InverseTransformPoint(world);
            return basin!=null && basin.Any(path=>Clipper.PointInPolygon(new Point64(p.x*100000.0,p.z*100000.0),path)!=PointInPolygonResult.IsOutside);
        }
        internal Vector3 Constrain(Vector3 origin,Vector3 target,float radius)
        {
            bool Fits(Vector3 p)=>Contains(p) && Contains(p+Vector3.right*radius) && Contains(p-Vector3.right*radius)
                && Contains(p+Vector3.forward*radius) && Contains(p-Vector3.forward*radius);
            if(Fits(target))return target;
            var a=origin;var b=target;
            for(int i=0;i<14;i++){var mid=(a+b)*.5f;if(Fits(mid))a=mid;else b=mid;}
            a.y=target.y;return a;
        }
        void ClearMeshes(){foreach(var mesh in meshes)Destroy(mesh);meshes.Clear();}
        void OnDestroy()=>ClearMeshes();
    }
}
