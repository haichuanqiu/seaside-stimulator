using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public enum CutAxis { X,Y,Z }
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider))]
    public sealed partial class RuntimeCutSurface : MonoBehaviour
    {
        public CutAxis axis=CutAxis.Z;
        public bool acceptsFloorInsets;
        HouseRoomConnectivity buildingPipeline;
        bool buildingPreview;
        bool structurePreview;
        internal void SetStructurePreview(bool preview)
        {
            Capture();
            structurePreview=preview;
            if(preview && !roomOutline)
            {
                if(collision){collision.enabled=false;collision.sharedMesh=null;}
                originalCollider.enabled=originalEnabled;
            }
            else if(!buildingPipeline && generated)
            {
                if(!collision)collision=gameObject.AddComponent<MeshCollider>();
                collision.sharedMesh=null;
                if(generated.vertexCount>0)collision.sharedMesh=generated;
                collision.enabled=generated.vertexCount>0;
                originalCollider.enabled=false;
            }
        }
        internal void SetBuildingPipeline(HouseRoomConnectivity owner,bool preview)
        {
            Capture();
            if(buildingPipeline==owner && buildingPreview==preview)return;
            buildingPipeline=owner;buildingPreview=preview;
            if(preview && (cuts.Count>0 || roomOutline)){GetComponent<Renderer>().enabled=true;Rebuild();return;}
            GetComponent<MeshFilter>().sharedMesh=original;
            GetComponent<Renderer>().enabled=preview;
            originalCollider.enabled=preview&&originalEnabled;
            if(collision){collision.enabled=false;collision.sharedMesh=null;}
            if(generated){Destroy(generated);generated=null;}
        }
        internal readonly Dictionary<RuntimeNegativeSpace,Path64> cuts=new Dictionary<RuntimeNegativeSpace,Path64>();
        internal readonly Dictionary<HouseBlockView,Path64> houseCuts=new Dictionary<HouseBlockView,Path64>();
        internal Bounds OriginalBounds { get { Capture(); return original.bounds; } }
        internal bool IntersectsRoomCut(RuntimeNegativeSpace source)
        {
            if(buildingPipeline&&source&&source.volume)
            {
                var box=source.volume;var matrix=transform.worldToLocalMatrix*box.transform.localToWorldMatrix;
                var min=Vector3.positiveInfinity;var max=Vector3.negativeInfinity;
                for(int i=0;i<8;i++){var p=matrix.MultiplyPoint3x4(box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
                return !buildingPipeline.SupportsWallArea(this,min,max);
            }
            return false;
        }
        internal bool IntersectsRoomCutBounds(Vector3 min,Vector3 max) =>
            buildingPipeline&&!buildingPipeline.SupportsWallArea(this,min,max);
        public bool SupportsOpening(RuntimeNegativeSpace source,bool allowBelowWall=false)
        {
            if(!source||!source.volume)return false;
            var opening=ProjectSource(source);if(opening==null)return false;
            var openingPaths=new Paths64{opening};
            if(allowBelowWall&&(axis==CutAxis.X||axis==CutAxis.Z))
            {
                // Door cutters deliberately extend below the floor to avoid a sill.
                // Only the part inside the wall's vertical range needs support.
                var min=Project(original.bounds.min,axis);const float extent=100000f;
                var clip=axis==CutAxis.X
                    ?Path(new List<Vector2>{new Vector2(min.x,-extent),new Vector2(extent,-extent),new Vector2(extent,extent),new Vector2(min.x,extent)})
                    :Path(new List<Vector2>{new Vector2(-extent,min.y),new Vector2(extent,min.y),new Vector2(extent,extent),new Vector2(-extent,extent)});
                openingPaths=Clipper.Intersect(openingPaths,new Paths64{clip},FillRule.NonZero);
                if(openingPaths.Count==0)return false;
            }
            var triangles=new Paths64();var vertices=original.vertices;var indices=original.triangles;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                var triangle=Path(new List<Vector2>{Project(vertices[indices[i]],axis),Project(vertices[indices[i+1]],axis),Project(vertices[indices[i+2]],axis)});
                var area=Clipper.Area(triangle);if(Math.Abs(area)<=1)continue;if(area<0)triangle.Reverse();triangles.Add(triangle);
            }
            if(triangles.Count==0)return false;
            var silhouette=roomOutline ? Subject() : Clipper.Union(triangles,FillRule.NonZero);
            var outside=Clipper.Difference(openingPaths,silhouette,FillRule.NonZero);
            foreach(var path in outside)if(Math.Abs(Clipper.Area(path))>Precision*Precision*.0001)return false;
            return true;
        }
        Mesh original,generated;
        BoxCollider originalCollider;
        MeshCollider collision;
        bool originalEnabled;
        internal BoxCollider proxy;
        const double Precision=100000;
        void Capture(){if(original)return;original=GetComponent<MeshFilter>().sharedMesh;originalCollider=GetComponent<BoxCollider>();originalEnabled=originalCollider.enabled;}
        internal void UpdateProxy(Transform root)
        {
            Capture();
            if(!proxy){var go=new GameObject("Cut surface query: "+name);go.layer=2;go.transform.SetParent(root,false);proxy=go.AddComponent<BoxCollider>();proxy.isTrigger=true;}
            proxy.transform.SetPositionAndRotation(transform.position,transform.rotation);
            var s=transform.lossyScale;var p=proxy.transform.parent.lossyScale;
            proxy.transform.localScale=new Vector3(s.x/p.x,s.y/p.y,s.z/p.z);
            if(outline==null){proxy.center=originalCollider.center;proxy.size=originalCollider.size;}
            else
            {
                var localBounds=new Bounds();
                for(int i=0;i<outline.Count;i++)
                {
                    var v=Point(outline[i]);
                    var vertex=new Vector3(v.x,original.bounds.center.y,v.y);
                    if(i==0)localBounds.center=vertex;else localBounds.Encapsulate(vertex);
                }
                proxy.center=localBounds.center;
                proxy.size=new Vector3(localBounds.size.x,original.bounds.size.y,localBounds.size.z);
            }
        }
        internal Path64 ProjectSource(RuntimeNegativeSpace source)
        {
            Capture();var box=source.volume;var matrix=transform.worldToLocalMatrix*box.transform.localToWorldMatrix;
            var normal=axis==CutAxis.X?Vector3.right:axis==CutAxis.Y?Vector3.up:Vector3.forward;
            var direction=matrix.MultiplyVector(Vector3.forward);
            if(Mathf.Abs(Vector3.Dot(direction.normalized,normal))<.999f)return null;
            var center=matrix.MultiplyPoint3x4(box.center);float half=Mathf.Abs(direction[(int)axis])*box.size.z*.5f;
            if(center[(int)axis]+half<original.bounds.min[(int)axis]||center[(int)axis]-half>original.bounds.max[(int)axis])return null;
            var points=new List<Vector2>();
            if(source.TryGetComponent<CurvedPool>(out var pool) && pool.Opening!=null)
                foreach(var p in pool.OpeningWorld()) points.Add(Project(transform.InverseTransformPoint(p),axis));
            else foreach(var corner in new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)})
                points.Add(Project(matrix.MultiplyPoint3x4(box.center+new Vector3(corner.x*box.size.x*.5f,corner.y*box.size.y*.5f,0)),axis));
            var path=Path(points);if(Clipper.Area(path)<0)path.Reverse();
            return Math.Abs(Clipper.Area(Clipper.Intersect(Subject(),new Paths64{path},FillRule.NonZero)))>1?path:null;
        }
        Paths64 Subject(){if(outline!=null)return new Paths64 { outline };var b=original.bounds;var lo=Project(b.min,axis);var hi=Project(b.max,axis);return new Paths64{Path(new List<Vector2>{lo,new Vector2(hi.x,lo.y),hi,new Vector2(lo.x,hi.y)})};}
        internal void Rebuild()
        {
            if(buildingPipeline&&!buildingPreview)return;
            Capture();if(cuts.Count==0 && houseCuts.Count==0 && platformInsets.Count==0 && outline==null){Restore();return;}
            var house=GetComponentInParent<HouseRoomConnectivity>(true);
            bool preview=structurePreview || (house && house.IsStructureEditing);
            var clips=new Paths64();foreach(var path in cuts.Values)clips.Add(path);foreach(var path in houseCuts.Values)clips.Add(path);
            var subject = Subject();
            var deck = clips.Count == 0 ? subject : Clipper.Difference(subject,clips,FillRule.NonZero);
            var result = CutChildPlatforms(deck,out var risers);
            var b=original.bounds;var normal=axis==CutAxis.X?Vector3.right:axis==CutAxis.Y?Vector3.up:Vector3.forward;
            var mesh=Extrude(result,b.min[(int)axis],b.max[(int)axis],axis,normal,"Runtime cut: "+name,risers);
            if(preview && !roomOutline)
            {
                if(collision){collision.enabled=false;collision.sharedMesh=null;}
                originalCollider.enabled=originalEnabled;
            }
            else
            {
                if(!collision)collision=gameObject.AddComponent<MeshCollider>();collision.sharedMesh=null;collision.enabled=mesh.vertexCount>0;if(mesh.vertexCount>0)collision.sharedMesh=mesh;
                originalCollider.enabled=false;
            }
            GetComponent<MeshFilter>().sharedMesh=mesh;if(generated)Destroy(generated);generated=mesh;
        }
        internal void Restore(){if(buildingPipeline&&!buildingPreview)return;if(!original)return;if(outline!=null || platformInsets.Count!=0 || houseCuts.Count!=0){Rebuild();return;}GetComponent<MeshFilter>().sharedMesh=original;if(originalCollider)originalCollider.enabled=originalEnabled;if(collision){collision.sharedMesh=null;collision.enabled=false;}if(generated)Destroy(generated);generated=null;}
        void OnDestroy(){if(proxy)Destroy(proxy.gameObject);if(generated)Destroy(generated);}
        static Vector3 Point3(Vector2 p,float d,CutAxis a)=>a==CutAxis.X?new Vector3(d,p.x,p.y):a==CutAxis.Y?new Vector3(p.x,d,p.y):new Vector3(p.x,p.y,d);
        static Vector2 Project(Vector3 p,CutAxis a)=>a==CutAxis.X?new Vector2(p.y,p.z):a==CutAxis.Y?new Vector2(p.x,p.z):new Vector2(p.x,p.y);
         internal static Mesh Extrude(Paths64 result,float min,float max,CutAxis axis,Vector3 normal,string meshName,List<PlatformRiser> risers=null,bool separateRingFaces=false,bool sides=true,float? innerBottom=null){
  Paths64 triangles=new Paths64();
  if(result.Count>0&&Clipper.Triangulate(result,out triangles,false)!=TriangulateResult.success)throw new InvalidOperationException("Negative-space triangulation failed for "+meshName);
  var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
  var caps=indices;
  var outerSides=separateRingFaces ? new List<int>() : indices;
  var innerSides=separateRingFaces ? new List<int>() : indices;
  Action<Vector3,Vector3,Vector3,Vector3> triangle=(a,b,c,n)=>{
   if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0){var swap=b;b=c;c=swap;}
   int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);uv.Add(Project(a,axis));uv.Add(Project(b,axis));uv.Add(Project(c,axis));indices.Add(start);indices.Add(start+1);indices.Add(start+2);
  };
  foreach(var tri in triangles){if(tri.Count!=3)continue;var a=Point(tri[0]);var b=Point(tri[1]);var c=Point(tri[2]);triangle(Point3(a,max,axis),Point3(b,max,axis),Point3(c,max,axis),normal);triangle(Point3(a,min,axis),Point3(b,min,axis),Point3(c,min,axis),-normal);}
  if(sides)foreach(var contour in result){
   indices=separateRingFaces && !Clipper.IsPositive(contour) ? innerSides : outerSides;
   for(int i=0;i<contour.Count;i++){
   Vector2 a=Point(contour[i]),b=Point(contour[(i+1)%contour.Count]),d=b-a;
   var outward=Point3(new Vector2(d.y,-d.x),0,axis).normalized;
   var startHeight=separateRingFaces && indices==innerSides ? innerBottom ?? min : min;
    var a0=Point3(a,startHeight,axis);var a1=Point3(a,max,axis);var b0=Point3(b,startHeight,axis);var b1=Point3(b,max,axis);
   triangle(a0,b0,b1,outward);triangle(a0,b1,a1,outward);
   }
  }
  if (risers != null)
      foreach (var wall in risers)
      {
          float start = max;
          // The extrusion already supplies the upper strip along an exposed cut edge.
          if (wall.adjoinsDeck && wall.height < max) start = min;
          if (wall.height < max && wall.height >= start) continue;
          var a = Point3(wall.a,start,axis);
          var b = Point3(wall.b,start,axis);
          var c = Point3(wall.b,wall.height,axis);
          var d = Point3(wall.a,wall.height,axis);
          var n = Vector3.Cross(b-a,c-a).normalized;
          int first = vertices.Count;
          triangle(a,b,c,n); triangle(a,c,d,n);
          triangle(a,b,c,-n); triangle(a,c,d,-n);
          var along = (b-a).normalized;
          for (int i=first;i<vertices.Count;i++)
              uv[i] = new Vector2(Vector3.Dot(vertices[i]-a,along),vertices[i][(int)axis]);
      }
  var mesh=new Mesh{name=meshName,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(caps,0);
  if(separateRingFaces){mesh.subMeshCount=3;mesh.SetTriangles(outerSides,1);mesh.SetTriangles(innerSides,2);}
  mesh.RecalculateNormals();mesh.RecalculateBounds();
  return mesh;
 }
 internal static Path64 Path(List<Vector2> points){var path=new Path64();foreach(var p in points)path.Add(new Point64((long)Math.Round(p.x*Precision),(long)Math.Round(p.y*Precision)));return path;}
 static Vector2 Point(Point64 p)=>new Vector2((float)(p.X/Precision),(float)(p.Y/Precision));

    }
}

