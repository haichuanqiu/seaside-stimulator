using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;
namespace Seaside {
// Intersect the wall strip with the visible floor mesh, including negative-space
// holes. Never project onto a distant lower storey or draw an unsupported strip.
[DefaultExecutionOrder(200)]
public class SupportedWallFootprint:MonoBehaviour {
 public float width;
 Mesh mesh;MeshRenderer meshRenderer;int lastStamp;bool initialized;
 public bool HasSupport=>mesh&&mesh.vertexCount>0;
 const double Precision=100000;
 static int supportFrame=-1,supportStamp;
 static readonly List<CuttableSolid> supports=new List<CuttableSolid>();
 public void Initialize(float wallWidth){
  width=wallWidth;gameObject.AddComponent<MeshFilter>();meshRenderer=gameObject.AddComponent<MeshRenderer>();
  var fill=new Material(Shader.Find("Universal Render Pipeline/Unlit"));fill.color=new Color(.74f,.84f,.72f);
  var edge=new Material(Shader.Find("Universal Render Pipeline/Unlit"));edge.color=new Color(.12f,.39f,.34f);
  meshRenderer.sharedMaterials=new[]{fill,edge};meshRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;meshRenderer.receiveShadows=false;
 }
 void OnEnable(){initialized=false;}
 void OnDestroy(){if(mesh)Destroy(mesh);}
 void LateUpdate(){RefreshSupport();}
 static void Gather(){
  if(supportFrame==Time.frameCount)return;supportFrame=Time.frameCount;supports.Clear();int hash=17;
  unchecked{foreach(var t in CuttableSolidTargets()){
   supports.Add(t);hash=hash*31+t.GetInstanceID();hash=hash*31+t.transform.localToWorldMatrix.GetHashCode();hash=hash*31+t.GetComponent<MeshFilter>().sharedMesh.GetInstanceID();
  }}supportStamp=hash;
 }
 static IEnumerable<CuttableSolid> CuttableSolidTargets(){
  foreach(var t in NegativeSpaceSystem.Targets){
   if(!t||!t.isActiveAndEnabled||t.axis!=CutAxis.Y||t.GetComponentInParent<PlacementPreview>())continue;
   var r=t.GetComponent<MeshRenderer>();var f=t.GetComponent<MeshFilter>();if(r&&r.enabled&&f&&f.sharedMesh)yield return t;
  }
 }
 public void RefreshSupport(bool force=false){
  if(force)supportFrame=-1;Gather();int stamp=supportStamp^transform.localToWorldMatrix.GetHashCode()^width.GetHashCode();
  if(!force&&initialized&&stamp==lastStamp)return;
  Rebuild();lastStamp=stamp;initialized=true;
 }
 void Rebuild(){
  var strip=new Paths64{new Path64{P(-width/2,-.09f),P(width/2,-.09f),P(width/2,.09f),P(-width/2,.09f)}};
  var planes=new Dictionary<int,Paths64>();
  var broad=new Bounds(transform.position,new Vector3(width*transform.lossyScale.x,.35f,.2f*transform.lossyScale.z));
  // Rotation changes the strip's world AABB.
  var a=transform.TransformVector(new Vector3(width,0,0));var b=transform.TransformVector(new Vector3(0,0,.2f));
  broad.size=new Vector3(Mathf.Abs(a.x)+Mathf.Abs(b.x),.35f*Mathf.Abs(transform.lossyScale.y),Mathf.Abs(a.z)+Mathf.Abs(b.z));
  foreach(var floor in supports){
   if(!floor.GetComponent<Renderer>().bounds.Intersects(broad))continue;
   var source=floor.GetComponent<MeshFilter>().sharedMesh;var vertices=source.vertices;var triangles=source.triangles;
   var toLocal=transform.worldToLocalMatrix*floor.transform.localToWorldMatrix;
   for(int i=0;i<triangles.Length;i+=3){
    var p=toLocal.MultiplyPoint3x4(vertices[triangles[i]]);var q=toLocal.MultiplyPoint3x4(vertices[triangles[i+1]]);var r=toLocal.MultiplyPoint3x4(vertices[triangles[i+2]]);
    var n=Vector3.Cross(q-p,r-p);if(n.sqrMagnitude<1e-12f||n.normalized.y<.999f)continue;
    float y=(p.y+q.y+r.y)/3;if(y<-.14f||y>.12f)continue;
    int plane=Mathf.RoundToInt(y*10000);if(!planes.TryGetValue(plane,out var paths)){paths=new Paths64();planes.Add(plane,paths);}
    paths.Add(new Path64{P(p.x,p.z),P(q.x,q.z),P(r.x,r.z)});
   }
  }
  var positions=new List<Vector3>();var fillIndices=new List<int>();var edgeIndices=new List<int>();
  foreach(var plane in planes){
   var floor=Clipper.Union(plane.Value,FillRule.NonZero);var clipped=Clipper.Intersect(strip,floor,FillRule.NonZero);
   if(clipped.Count==0)continue;
   float y=plane.Key/10000f+.012f;
   AddTriangles(clipped,y,positions,fillIndices);
   var inset=Clipper.InflatePaths(clipped,-.012*Precision,JoinType.Miter,EndType.Polygon);
   AddTriangles(Clipper.Difference(clipped,inset,FillRule.NonZero),y+.001f,positions,edgeIndices);
  }
  var next=new Mesh{name="Supported wall footprint",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};next.SetVertices(positions);next.subMeshCount=2;next.SetTriangles(fillIndices,0);next.SetTriangles(edgeIndices,1);next.RecalculateNormals();next.RecalculateBounds();
  GetComponent<MeshFilter>().sharedMesh=next;meshRenderer.enabled=positions.Count>0;if(mesh)Destroy(mesh);mesh=next;
 }
 static Point64 P(float x,float y)=>new Point64((long)Math.Round(x*Precision),(long)Math.Round(y*Precision));
 static void AddTriangles(Paths64 paths,float y,List<Vector3> vertices,List<int> indices){
  if(paths.Count==0||Clipper.Triangulate(paths,out var triangles,false)!=TriangulateResult.success)return;
  foreach(var tri in triangles){if(tri.Count!=3)continue;int first=vertices.Count;foreach(var p in tri)vertices.Add(new Vector3((float)(p.X/Precision),y,(float)(p.Y/Precision)));
   indices.Add(first);if(Vector3.Cross(vertices[first+1]-vertices[first],vertices[first+2]-vertices[first]).y>0){indices.Add(first+1);indices.Add(first+2);}else{indices.Add(first+2);indices.Add(first+1);}
  }
 }
}
}
