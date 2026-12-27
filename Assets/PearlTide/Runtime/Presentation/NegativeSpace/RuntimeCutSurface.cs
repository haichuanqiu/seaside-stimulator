using System.Linq;
using System;
using System.Collections.Generic;
using PearlClipperLib;
using FinishCache=PearlTide.Presentation.BuildingGeometry.FinishPreviewCache;
using UnityEngine;
namespace PearlTide.Presentation
{
    public enum CutAxis { X,Y,Z }
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(BoxCollider))]
    public sealed class RuntimeCutSurface : MonoBehaviour
    {
        internal static bool IsWindow(RuntimeNegativeSpace source) =>
            source.GetComponent<BezierWindow>() ||
            source.GetComponentInParent<NodeView>() is NodeView view && view.Definition && view.Definition.HasTag("window");
        public CutAxis axis=CutAxis.Z;
        public bool acceptsFloorInsets;
        BeachExcavation beach;
        void OnEnable()
        {
            if(!acceptsFloorInsets || axis!=CutAxis.Y)return;
            beach=GetComponentInParent<BeachExcavation>();
            if(beach)beach.Register(this);
        }
        void OnDisable(){if(beach)beach.Remove(this);}
        internal Path64 SandOutline => outline;
        internal DryFootprint SandFootprint()
        {
            Capture();
            return new DryFootprint(Subject()[0].ConvertAll(Point));
        }
        HouseRoomConnectivity buildingPipeline;
        internal BuildingGeometry.CoreOccupancyData FinishedFixtureCore => buildingPipeline ? buildingPipeline.FinishedFixtureCore : null;
        internal HouseRoomConnectivity.WallSupport WallSupport;
        bool buildingPreview;
        bool structurePreview;
        internal void SetStructurePreview(bool preview)
        {
            Capture();
            structurePreview=preview;
            if(preview && !roomOutline && !acceptsFloorInsets)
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
            if(buildingPipeline==owner && buildingPreview==preview){if(preview)RefreshSiding();return;}
            buildingPipeline=owner;buildingPreview=preview;
            if(preview && (cuts.Count>0 || roomOutline)){GetComponent<Renderer>().enabled=true;Rebuild();return;}
            GetComponent<MeshFilter>().sharedMesh=original;
            GetComponent<Renderer>().enabled=preview;
            originalCollider.enabled=preview&&originalEnabled;
            if(collision){collision.enabled=false;collision.sharedMesh=null;}
            if(generated){Destroy(generated);generated=null;}
            RefreshSiding();
        }
        Mesh sidingPreview,sidingSource;
        Vector3 sidingScale;
        int sidingPattern=-1;
        int sidingRevision;
        int shapeRevision;
        void CacheWall(int pattern,Mesh mesh,bool speculative=false)
        {
            FinishCache.Store(this,pattern.ToString(),mesh,FinishCache.Size(mesh),()=>BuildingGeometry.MeshBuilder.Release(mesh),speculative);
        }
        internal System.Threading.Tasks.Task WarmWall(int pattern,Func<bool> valid)
        {
            if(!buildingPreview || axis==CutAxis.Y || pattern==sidingPattern || !sidingSource ||
                FinishCache.Has(this,pattern.ToString()) || !TryGetComponent<HouseVisualPart>(out var part) ||
                part.kind!=HouseVisualPartKind.Wall || part.outwardNormal.sqrMagnitude<.99f || sidingSource.vertexCount==0)
                return System.Threading.Tasks.Task.CompletedTask;
            int version=shapeRevision;
            return BuildingGeometry.WallCladding.Generate(()=>this && valid() && version==shapeRevision && buildingPreview && pattern!=sidingPattern,
                BuildingGeometry.WallCladding.Preview(sidingSource,sidingScale,part.outwardNormal,pattern,transform,returns),
                "Wall cladding preview",mesh=>CacheWall(pattern,mesh,true));
        }
        List<(Vector4 bounds,bool joined)> returns;
        static readonly List<(Vector4 bounds,bool joined)> previewCuts=new();
        internal void RefreshSiding()
        {
            if(axis==CutAxis.Y || (!buildingPreview && !sidingSource && sidingPattern<0))return;
            int pattern=buildingPreview && axis!=CutAxis.Y ? BuildingGeometry.WallCladding.Pattern(GetComponent<Renderer>().sharedMaterial) : -1;
            var source=generated ? generated : original;
            var scale=transform.lossyScale;
            var part=GetComponent<HouseVisualPart>();
            if(!part || part.kind!=HouseVisualPartKind.Wall)return;
            previewCuts.Clear();
            if(buildingPreview && buildingPipeline)
                BuildingGeometry.WallCladding.PreviewReturns(part,buildingPipeline.PreviewWalls,previewCuts);
            bool same=previewCuts.Count==(returns?.Count??0);
            for(int i=0;same && i<previewCuts.Count;i++)same=previewCuts[i]==returns[i];
            bool unchanged=same && source==sidingSource && scale==sidingScale && buildingPreview;
            if(unchanged && pattern==sidingPattern)
            {
                if(sidingPreview)GetComponent<MeshFilter>().sharedMesh=sidingPreview;
                return;
            }
            if(!unchanged){shapeRevision++;FinishCache.Clear(this);}
            if(sidingPreview)
            {
                if(unchanged)CacheWall(sidingPattern,sidingPreview);
                else Destroy(sidingPreview);
            }
            sidingPreview=null;
            sidingPattern=pattern;sidingSource=buildingPreview?source:null;sidingScale=scale;
            returns?.Clear();
            if(previewCuts.Count>0)(returns??=new List<(Vector4,bool)>()).AddRange(previewCuts);
            int request=++sidingRevision;
            var filter=GetComponent<MeshFilter>();
            if(pattern>=0 && (sidingPreview=FinishCache.Take<Mesh>(this,pattern.ToString())))
            {filter.sharedMesh=sidingPreview;return;}
            filter.sharedMesh=source;
            if(pattern>=0 && source && source.vertexCount>0 && part
                && part.kind==HouseVisualPartKind.Wall && part.outwardNormal.sqrMagnitude>.99f)
                BuildingGeometry.WallCladding.Schedule(()=>this && buildingPreview && request==sidingRevision && source && filter,
                    BuildingGeometry.WallCladding.Preview(source,scale,part.outwardNormal,pattern,transform,returns),
                    "Wall cladding preview",ready=>{sidingPreview=ready;filter.sharedMesh=ready;});
        }
        internal readonly Dictionary<RuntimeNegativeSpace,Path64> cuts=new Dictionary<RuntimeNegativeSpace,Path64>();
        internal readonly Dictionary<HouseBlockView,Path64> houseCuts=new Dictionary<HouseBlockView,Path64>();
        internal Bounds OriginalBounds { get { Capture(); return original.bounds; } }
        internal bool IntersectsRoomCut(RuntimeNegativeSpace source)
        {
            if(buildingPipeline&&source&&source.volume)
            {
                if(source.TryGetComponent<BezierWindow>(out var window))
                    return !FitsWindowOutline(window.transform,window.Outline);
                var box=source.volume;var matrix=transform.worldToLocalMatrix*box.transform.localToWorldMatrix;
                var min=Vector3.positiveInfinity;var max=Vector3.negativeInfinity;
                for(int i=0;i<8;i++){var p=matrix.MultiplyPoint3x4(box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
                return !buildingPipeline.SupportsWallArea(this,min,max,false);
            }
            return false;
        }
        internal bool IntersectsRoomCutBounds(Vector3 min,Vector3 max,Vector3[] offsets=null,Vector3 origin=default) =>
            buildingPipeline&&!buildingPipeline.SupportsWallArea(this,min,max,offsets!=null,offsets,origin);
        internal void WindowSlideDirections(Transform window,List<Vector2> directions)
        {
            if(!HasWallOutline)return;
            var toWindow=window.worldToLocalMatrix*transform.localToWorldMatrix;
            for(int i=0;i<outline.Count;i++)
            {
                var d=Point(outline[(i+1)%outline.Count])-Point(outline[i]);
                var local=axis==CutAxis.X ? new Vector3(0,d.x,d.y) : new Vector3(d.x,d.y,0);
                Vector2 tangent=toWindow.MultiplyVector(local);
                if(tangent.sqrMagnitude>1e-12f)directions.Add(tangent.normalized);
            }
        }

        internal bool FitsWindowOutline(Transform window,IReadOnlyList<Vector2> points)
        {
            Capture();
            var matrix=transform.worldToLocalMatrix*window.localToWorldMatrix;
            var projected=new List<Vector2>(points.Count);
            foreach(var point in points)projected.Add(Project(matrix.MultiplyPoint3x4(point),axis));
            return FitsWindowPath(Path(projected),.15f);
        }
        internal bool FitsWindowOpening(RuntimeNegativeSpace source)
        {
            if(!source || !source.volume)return false;
            var opening=ProjectSource(source);
            return opening!=null && (source.GetComponent<BezierWindow>() ?
                FitsWindowPath(opening,.15f) : SupportsOpeningPath(opening,false) && !IntersectsRoomCut(source));
        }

        bool FitsWindowPath(Path64 opening,float margin)
        {
            if(opening==null || axis==CutAxis.Y)return false;
            if(!Clipper.IsPositive(opening))opening.Reverse();
            var wall=roomOutline?Subject():OriginalSilhouette();
            var openingPaths=new Paths64{opening};
            var scale=transform.lossyScale;
            float localMargin=margin/Mathf.Max(.001f,Mathf.Abs(scale.y),Mathf.Abs(axis==CutAxis.X?scale.z:scale.x));
            var allowed=Clipper.InflatePaths(wall,localMargin*Precision,JoinType.Round,EndType.Polygon);
            if(Math.Abs(Clipper.Area(Clipper.Difference(openingPaths,allowed,FillRule.NonZero)))>1)return false;
            var overlap=Clipper.Intersect(openingPaths,wall,FillRule.NonZero);
            bool hasWall=false;
            foreach(var path in overlap)
            {
                if(Clipper.Area(path)<=1)continue;
                hasWall=true;
                if(!buildingPipeline)continue;
                var points=path.ConvertAll(p=>Point3(Point(p),original.bounds.center[(int)axis],axis)).ToArray();
                if(!buildingPipeline.SupportsWallArea(this,default,default,true,points))return false;
            }
            return hasWall;
        }
        public bool SupportsOpening(RuntimeNegativeSpace source,bool allowBelowWall=false)
        {
            if(!source||!source.volume)return false;
            if(IsWindow(source))return FitsWindowOpening(source);
            var opening=ProjectSource(source);if(opening==null)return false;
            return SupportsOpeningPath(opening,allowBelowWall);
        }
        bool SupportsOpeningPath(Path64 opening,bool allowBelowWall)
        {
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
            var silhouette=roomOutline?Subject():OriginalSilhouette();
            var outside=Clipper.Difference(openingPaths,silhouette,FillRule.NonZero);
            foreach(var path in outside)if(Math.Abs(Clipper.Area(path))>Precision*Precision*.0001)return false;
            return true;
        }
        Paths64 originalSilhouette;
        Paths64 OriginalSilhouette()
        {
            if(originalSilhouette!=null)return originalSilhouette;
            var triangles=new Paths64();var vertices=original.vertices;var indices=original.triangles;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                var triangle=Path(new List<Vector2>{Project(vertices[indices[i]],axis),Project(vertices[indices[i+1]],axis),Project(vertices[indices[i+2]],axis)});
                var area=Clipper.Area(triangle);if(Math.Abs(area)<=1)continue;if(area<0)triangle.Reverse();triangles.Add(triangle);
            }
            return originalSilhouette=Clipper.Union(triangles,FillRule.NonZero);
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
                    var vertex=Point3(v,original.bounds.center[(int)axis],axis);
                    if(i==0)localBounds.center=vertex;else localBounds.Encapsulate(vertex);
                }
                proxy.center=localBounds.center;
                var size=localBounds.size;
                size[(int)axis]=original.bounds.size[(int)axis];
                proxy.size=size;
            }
        }
        internal bool HasWallOutline=>roomOutline && axis!=CutAxis.Y;

        // The legal origins of a rectangular fixture are the wall polygon inset by
        // the four offsets of its frame. Keep the nearest legal origin to the cursor.
        internal bool FitWallOutline(Vector3 min,Vector3 max,ref Vector3 origin,Vector3[] offsets=null,float size=1f)
        {
            if(!HasWallOutline)return true;
            var lo=Project(min,axis);var hi=Project(max,axis);
            var wanted=Project(origin,axis);
            var bounds=OriginalBounds;
            var a0=Project(bounds.min,axis)-hi-Vector2.one;
            var a1=Project(bounds.max,axis)-lo+Vector2.one;
            var allowed=new List<Vector2>{a0,new(a1.x,a0.y),a1,new(a0.x,a1.y)};
            bool positive=Clipper.IsPositive(outline);
            bool fits=true;
            for(int i=0;i<outline.Count;i++)
            {
                var a=Point(outline[i]);var b=Point(outline[(i+1)%outline.Count]);
                var d=b-a;if(d.sqrMagnitude<1e-12f)continue;
                var n=Vector2.Perpendicular(d).normalized*(positive?1:-1);
                var corner=new Vector2(n.x>=0?lo.x:hi.x,n.y>=0?lo.y:hi.y);
                float support=Vector2.Dot(n,corner);
                if(offsets!=null)
                {
                    support=float.PositiveInfinity;
                    foreach(var offset in offsets)support=Mathf.Min(support,Vector2.Dot(n,Project(offset,axis))*size);
                }
                float Distance(Vector2 p)=>Vector2.Dot(n,p-a)+support+.00001f;
                fits&=Distance(wanted)>=0;
                var next=new List<Vector2>();var prev=allowed[allowed.Count-1];float dp=Distance(prev);
                foreach(var p in allowed)
                {
                    float ds=Distance(p);
                    if((dp<0)!=(ds<0))next.Add(Vector2.Lerp(prev,p,dp/(dp-ds)));
                    if(ds>=0)next.Add(p);
                    prev=p;dp=ds;
                }
                if(next.Count==0)return false;
                allowed=next;
            }
            if(fits)return true;
            var closest=wanted;float best=float.PositiveInfinity;
            var scale=Project(transform.lossyScale,axis);
            for(int i=0;i<allowed.Count;i++)
            {
                var a=allowed[i];var d=allowed[(i+1)%allowed.Count]-a;
                var world=Vector2.Scale(scale,d);
                float t=world.sqrMagnitude>0 ? Mathf.Clamp01(Vector2.Dot(Vector2.Scale(scale,wanted-a),world)/world.sqrMagnitude) : 0;
                var p=a+t*d;float distance=Vector2.Scale(scale,p-wanted).sqrMagnitude;
                if(distance<best){best=distance;closest=p;}
            }
            origin=Point3(closest,origin[(int)axis],axis);
            return true;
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
            if(source.Profile!=null && axis==CutAxis.Y)
            {
                foreach(var p in source.Profile.At(matrix,original.bounds.max.y))points.Add(Project(p,axis));
                if(points.Count<3)return null;
            }
            else if(source.TryGetComponent<CurvedPool>(out var pool) && pool.Opening!=null)
                foreach(var p in pool.OpeningWorld()) points.Add(Project(transform.InverseTransformPoint(p),axis));
            else if(source.TryGetComponent<BezierWindow>(out var window))
                foreach(var p in window.Outline)points.Add(Project(matrix.MultiplyPoint3x4(new Vector3(p.x,p.y,0)),axis));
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
            if(preview && !roomOutline && !acceptsFloorInsets)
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
            RefreshSiding();
        }
        internal void Restore(){if(buildingPipeline&&!buildingPreview)return;if(!original)return;if(outline!=null || platformInsets.Count!=0 || houseCuts.Count!=0){Rebuild();return;}GetComponent<MeshFilter>().sharedMesh=original;if(originalCollider)originalCollider.enabled=originalEnabled;if(collision){collision.sharedMesh=null;collision.enabled=false;}if(generated)Destroy(generated);generated=null;RefreshSiding();}
        void OnDestroy(){FinishCache.Clear(this);if(proxy)Destroy(proxy.gameObject);if(generated)Destroy(generated);if(sidingPreview)Destroy(sidingPreview);}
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
        // Footprints and heights in the uncut parent deck mesh's own coordinates.
        readonly List<(Path64 path, float height)> platformInsets = new();

        Path64 outline;
        internal void SetOutline(PearlTide.Model.Buildings.PlatformOutline shape)
        {
            GetComponentInParent<GroundedPosts>()?.SetFootprint(transform,shape);
            var contour = shape == null ? null : Path(shape.Sample());
            if (outline == null ? contour == null : contour != null && outline.SequenceEqual(contour)) return;
            outline = contour;
            Rebuild();
        }

        internal void SetRoomOutline(List<Vector2> points)
        {
            roomOutline=points!=null;
            outline=points==null ? null : Clipper.TrimCollinear(Path(points));
            if(outline!=null && !Clipper.IsPositive(outline))outline.Reverse();
            Rebuild();
        }
        bool roomOutline;

        // Test the timber footprint so a curved edge covering only a corner also caps the post.
        internal bool OverlapsPost(Matrix4x4 post, Bounds bounds)
        {
            Capture();
            var matrix=transform.worldToLocalMatrix*post;
            var footprint=new List<Vector2>(4);
            void Corner(float x,float z) => footprint.Add(Project(matrix.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z)),CutAxis.Y));
            Corner(bounds.min.x,bounds.min.z); Corner(bounds.max.x,bounds.min.z);
            Corner(bounds.max.x,bounds.max.z); Corner(bounds.min.x,bounds.max.z);
            return Clipper.Intersect(Subject(),new Paths64 { Path(footprint) },FillRule.NonZero).Count!=0;
        }

        internal float PlatformUnderside
        {
            get { Capture(); return transform.TransformPoint(original.bounds.min).y; }
        }

        internal void SetChildPlatforms(IEnumerable<RuntimeCutSurface> children)
        {
            bool changed = false;
            int count = 0;
            foreach (var child in children)
            {
                child.Capture();
                var bounds = child.original.bounds;
                var matrix = transform.worldToLocalMatrix * child.transform.localToWorldMatrix;
                Vector3 Corner(float x,float z) => matrix.MultiplyPoint3x4(new Vector3(x,bounds.max.y,z));
                var corner = Corner(bounds.min.x,bounds.min.z);
                var vertices = child.Subject()[0].Select(pt => {
                    var v=Point(pt);
                    return Project(Corner(v.x,v.y),CutAxis.Y);
                }).ToList();
                var path=Path(vertices);
                Capture();
                if (Clipper.Intersect(Subject(),new Paths64 { path },FillRule.NonZero).Count==0) continue;
                if (count == platformInsets.Count) { platformInsets.Add((path,corner.y)); changed = true; }
                else if (!platformInsets[count].path.SequenceEqual(path) || Mathf.Abs(platformInsets[count].height-corner.y) > .0001f)
                {
                    platformInsets[count] = (path,corner.y);
                    changed = true;
                }
                count++;
            }
            if (count < platformInsets.Count)
            {
                platformInsets.RemoveRange(count,platformInsets.Count-count);
                changed = true;
            }
            if (changed) Rebuild();
        }

        internal struct PlatformRiser
        {
            public Vector2 a,b;
            public float height;
            public bool adjoinsDeck;
        }

        // Clipper may split a footprint edge at an ordinary floor opening or another platform.
        static bool OnBoundary(Point64 a, Point64 b, Paths64 contours)
        {
            static bool OnSegment(double x,double y,Point64 p,Point64 q)
            {
                double dx=q.X-p.X, dy=q.Y-p.Y, len=Math.Sqrt(dx*dx+dy*dy);
                if (len==0) return false;
                double along=(x-p.X)*dx+(y-p.Y)*dy;
                return along>=-len && along<=len*len+len && Math.Abs((x-p.X)*dy-(y-p.Y)*dx)<=1.5*len;
            }
            double x=(a.X+b.X)*.5,y=(a.Y+b.Y)*.5;
            foreach (var contour in contours)
                for (int i=0;i<contour.Count;i++)
                    if (OnSegment(x,y,contour[i],contour[(i+1)%contour.Count])) return true;
            return false;
        }

        Paths64 CutChildPlatforms(Paths64 deck,out List<PlatformRiser> walls)
        {
            walls = null;
            if (platformInsets.Count==0) return deck;
            var footprints=new Paths64(platformInsets.Select(p=>p.path));
            var result=Clipper.Difference(deck,footprints,FillRule.NonZero);
            walls=new List<PlatformRiser>();
            for (int i=0;i<footprints.Count;i++)
            {
                var inset=platformInsets[i];
                if (Mathf.Abs(inset.height-original.bounds.max.y)<.0001f) continue;
                var footprint=new Paths64 { inset.path };
                var overlap=Clipper.Intersect(deck,footprint,FillRule.NonZero);
                if (footprints.Count>1)
                    overlap=Clipper.Difference(overlap,new Paths64(footprints.Where((p,j)=>i!=j)),FillRule.NonZero);
                foreach (var contour in overlap)
                    for (int j=0;j<contour.Count;j++)
                    {
                        var a=contour[j]; var b=contour[(j+1)%contour.Count];
                        if (OnBoundary(a,b,footprint))
                            walls.Add(new PlatformRiser { a=Point(a), b=Point(b), height=inset.height, adjoinsDeck=OnBoundary(a,b,result) });
                    }
            }
            return result;
        }

    }
}
