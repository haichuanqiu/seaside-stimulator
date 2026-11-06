using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;
namespace Seaside {
// Exact contour subtraction for extruded architectural panels. No shader discard:
// caps, hole reveals, underside and collision all use the same regenerated mesh.
[RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
public class CuttableSolid:MonoBehaviour {
 public CutAxis axis=CutAxis.Y;
 Mesh original,generated;Collider originalCollider;bool originalColliderEnabled;
 MeshCollider cutCollider;int lastSignature;bool initialized,hasSignature;
 const double Precision=100000;
 public bool HasCut {get;private set;}
 public float RemainingArea {get;private set;}
 public Mesh SourceMesh {get{Capture();return original;}}
 void Awake(){Capture();}
 void Capture(){if(initialized)return;original=GetComponent<MeshFilter>().sharedMesh;originalCollider=GetComponent<Collider>();originalColliderEnabled=originalCollider&&originalCollider.enabled;initialized=true;}
 public void SetClippedBase(Mesh mesh,Collider collider){Capture();original=mesh;originalCollider=collider;originalColliderEnabled=collider.enabled;hasSignature=false;}
 void OnEnable(){NegativeSpaceSystem.Targets.Add(this);hasSignature=false;}
 void OnDisable(){NegativeSpaceSystem.Targets.Remove(this);}
 void OnDestroy(){if(generated)Destroy(generated);}
 public void Refresh(List<NegativeSpaceSource> sources,int sourceHash){
  Capture();int signature=sourceHash^transform.localToWorldMatrix.GetHashCode()^(int)axis;
  if(hasSignature&&signature==lastSignature)return;
  Rebuild(sources);lastSignature=signature;hasSignature=true;
 }
 public void Rebuild(List<NegativeSpaceSource> sources){
  Capture();var bounds=original.bounds;var lo=NegativeSpaceSource.Project(bounds.min,axis);var hi=NegativeSpaceSource.Project(bounds.max,axis);
  var subject=new Paths64{Path(new List<Vector2>{lo,new Vector2(hi.x,lo.y),hi,new Vector2(lo.x,hi.y)})};
  // Room clipping may leave an irregular outline. Keep its actual cap triangles
  // rather than recreating a rectangular bounds before applying net openings.
  if(GetComponentInParent<RoomClippedItem>()||GetComponentInParent<BezierBoardwalk>()||GetComponent<BuildingSurface>()&&GetComponent<BuildingSurface>().polygon){
   var caps=new Paths64();var capVertices=original.vertices;var capTriangles=original.triangles;
   for(int i=0;i<capTriangles.Length;i+=3){var a=capVertices[capTriangles[i]];var b=capVertices[capTriangles[i+1]];var c=capVertices[capTriangles[i+2]];if(Mathf.Abs(a[(int)axis]-bounds.max[(int)axis])<.0001f&&Mathf.Abs(b[(int)axis]-bounds.max[(int)axis])<.0001f&&Mathf.Abs(c[(int)axis]-bounds.max[(int)axis])<.0001f)caps.Add(Path(new List<Vector2>{NegativeSpaceSource.Project(a,axis),NegativeSpaceSource.Project(b,axis),NegativeSpaceSource.Project(c,axis)}));}
   subject=Clipper.Union(caps,FillRule.NonZero);
  }
  var clips=new Paths64();var normal=NegativeSpaceSource.Direction(axis);float min=bounds.min[(int)axis],max=bounds.max[(int)axis];
  foreach(var source in sources){
   if(!source||!source.Eligible||source.transform==transform||transform.IsChildOf(source.transform)||source.excludedRoot&&transform.IsChildOf(source.excludedRoot))continue;
   var sourceMatrix=source.SourceMatrix;
   var direction=transform.InverseTransformVector(sourceMatrix.MultiplyVector(NegativeSpaceSource.Direction(source.Axis)));
   // A single directional source can only cut panels along that direction.
   if(direction.sqrMagnitude<.000001f||Mathf.Abs(Vector3.Dot(direction.normalized,normal))<.9999f)continue;
   float center=transform.InverseTransformPoint(sourceMatrix.MultiplyPoint3x4(Vector3.zero))[(int)axis];
   float half=Mathf.Abs(direction[(int)axis])*source.ContactDepth/2;
   if(center+half<min-.0001f||center-half>max+.0001f)continue;
   var projected=new Paths64();foreach(var contour in source.Contours){
    if(contour.points.Count<3)continue;var points=new List<Vector2>();
    foreach(var p in contour.points)points.Add(NegativeSpaceSource.Project(transform.InverseTransformPoint(sourceMatrix.MultiplyPoint3x4(NegativeSpaceSource.Point(p,0,source.Axis))),axis));
    projected.Add(Path(points));
   }
   // Resolve each profile's holes first; different sources then combine by union.
   if(projected.Count>0)clips.AddRange(Clipper.Union(projected,FillRule.EvenOdd));
  }
  if(clips.Count==0){RestoreOriginal();return;}
  clips=Clipper.Union(clips,FillRule.NonZero);
  var result=Clipper.Difference(subject,clips,FillRule.NonZero);
  double originalArea=Math.Abs(Clipper.Area(subject));double area=Math.Abs(Clipper.Area(result));
  RemainingArea=(float)(area/(Precision*Precision));
  if(originalArea-area<1){RestoreOriginal();return;}
  var mesh = Extrude(result, min, max, axis, normal, "Directional cut: " + name);
  if(!cutCollider)cutCollider=gameObject.AddComponent<MeshCollider>();cutCollider.sharedMesh=null;cutCollider.enabled=mesh.vertexCount>0;if(mesh.vertexCount>0)cutCollider.sharedMesh=mesh;
  if(originalCollider)originalCollider.enabled=false;
  GetComponent<MeshFilter>().sharedMesh=mesh;if(generated)Destroy(generated);generated=mesh;HasCut=true;
 }
 internal static Mesh Extrude(Paths64 result,float min,float max,CutAxis axis,Vector3 normal,string meshName){
  Paths64 triangles=new Paths64();
  if(result.Count>0&&Clipper.Triangulate(result,out triangles,false)!=TriangulateResult.success)throw new InvalidOperationException("Negative-space triangulation failed for "+meshName);
  var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
  Action<Vector3,Vector3,Vector3,Vector3> triangle=(a,b,c,n)=>{
   if(Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0){var swap=b;b=c;c=swap;}
   int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);uv.Add(NegativeSpaceSource.Project(a,axis));uv.Add(NegativeSpaceSource.Project(b,axis));uv.Add(NegativeSpaceSource.Project(c,axis));indices.Add(start);indices.Add(start+1);indices.Add(start+2);
  };
  foreach(var tri in triangles){if(tri.Count!=3)continue;var a=Point(tri[0]);var b=Point(tri[1]);var c=Point(tri[2]);triangle(NegativeSpaceSource.Point(a,max,axis),NegativeSpaceSource.Point(b,max,axis),NegativeSpaceSource.Point(c,max,axis),normal);triangle(NegativeSpaceSource.Point(a,min,axis),NegativeSpaceSource.Point(b,min,axis),NegativeSpaceSource.Point(c,min,axis),-normal);}
  foreach(var contour in result)for(int i=0;i<contour.Count;i++){
   Vector2 a=Point(contour[i]),b=Point(contour[(i+1)%contour.Count]),d=b-a;
   var outward=NegativeSpaceSource.Point(new Vector2(d.y,-d.x),0,axis).normalized;
   var a0=NegativeSpaceSource.Point(a,min,axis);var a1=NegativeSpaceSource.Point(a,max,axis);var b0=NegativeSpaceSource.Point(b,min,axis);var b1=NegativeSpaceSource.Point(b,max,axis);
   triangle(a0,b0,b1,outward);triangle(a0,b1,a1,outward);
  }
  var mesh=new Mesh{name=meshName,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
  return mesh;
 }
 void RestoreOriginal(){GetComponent<MeshFilter>().sharedMesh=original;if(originalCollider)originalCollider.enabled=originalColliderEnabled;if(cutCollider){cutCollider.enabled=false;cutCollider.sharedMesh=null;}if(generated){Destroy(generated);generated=null;}HasCut=false;}
 static Path64 Path(List<Vector2> points){var path=new Path64();foreach(var p in points)path.Add(new Point64((long)Math.Round(p.x*Precision),(long)Math.Round(p.y*Precision)));return path;}
 static Vector2 Point(Point64 p)=>new Vector2((float)(p.X/Precision),(float)(p.Y/Precision));
 public static void Register(GameObject go,string part){
  bool horizontal=part=="Deck"||part=="Deck seam"||part=="Boardwalk"||part=="Plank"||part=="Floating floor"||part=="Floor seam"||part=="Module roof"||part=="Module floor";
  if(horizontal||part=="Wall panel"){var target=go.AddComponent<CuttableSolid>();target.axis=horizontal?CutAxis.Y:CutAxis.Z;}
 }
}
}
