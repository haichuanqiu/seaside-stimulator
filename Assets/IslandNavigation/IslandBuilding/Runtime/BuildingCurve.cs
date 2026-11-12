using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralBay.Building {
 [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
 public sealed class BuildingCurve : MonoBehaviour {
  [Serializable] public sealed class AnchorLink { public int pointIndex; public string targetId; }
  [Serializable] public sealed class Data { public List<Vector3> points = new List<Vector3>(); public float width = 2; public float surfaceOffset; public string parentId; public float parentT; public int parentSide; public Vector3 parentOffset; public List<AnchorLink> anchorLinks = new List<AnchorLink>(); }
  public bool isSlide;
  public Material[] boardwalkMaterials;
  public Material ropeMaterial;
  public Material slideSurfaceMaterial, slideSideMaterial, slideStepMaterial;
  public Data data = new Data();
  public event Action Changed;
  Mesh mesh, collisionMesh;
  readonly List<BoardwalkMeshBuilder.Opening> openings = new List<BoardwalkMeshBuilder.Opening>();
  Vector3 junctionExtension;
  Vector3 startAnchorExtension, endAnchorExtension;
  public bool HasLinkedParent { get; private set; }
  public bool HasStartAnchor { get; private set; }
  public bool HasEndAnchor { get; private set; }
  public int Count => data.points.Count;
  public Vector3 Point(int index) => data.points[Mathf.Clamp(index, 0, Count - 1)];
  public void SetPoint(int index, Vector3 value) { if (index < 0 || index >= Count) return; data.points[index] = value; Rebuild(); }
  public void SetWidth(float value) { data.width = Mathf.Clamp(value, .6f, 8f); Rebuild(); }
  public void AddPoint(int index) {
   if (Count >= 32 || Count < 2) return;
   index = Mathf.Clamp(index, 0, Count - 1);
   var p = index == Count - 1 ? data.points[index] + (data.points[index] - data.points[index - 1]) : (data.points[index] + data.points[index + 1]) * .5f;
   data.points.Insert(index + 1, p);if(data.anchorLinks!=null)foreach(var link in data.anchorLinks)if(link!=null && link.pointIndex>index)link.pointIndex++;Rebuild();
  }
  public void RemovePoint(int index) { if (Count <= 2 || index < 0 || index >= Count) return; data.points.RemoveAt(index);if(data.anchorLinks!=null){data.anchorLinks.RemoveAll(link=>link==null || link.pointIndex==index);foreach(var link in data.anchorLinks)if(link.pointIndex>index)link.pointIndex--;}Rebuild(); }
  static List<AnchorLink> CopyLinks(List<AnchorLink> links) { var result=new List<AnchorLink>();if(links!=null)foreach(var link in links)if(link!=null)result.Add(new AnchorLink{pointIndex=link.pointIndex,targetId=link.targetId});return result; }
  public Data CopyData() => new Data { points = new List<Vector3>(data.points), width = data.width, surfaceOffset = data.surfaceOffset, parentId = data.parentId, parentT = data.parentT, parentSide = data.parentSide, parentOffset = data.parentOffset, anchorLinks=CopyLinks(data.anchorLinks) };
  public void SetData(Data value) { if (value == null || value.points == null || value.points.Count < 2 || value.points.Count > 32) return; data = new Data { points = new List<Vector3>(value.points), width = Mathf.Clamp(value.width, .6f, 8f), surfaceOffset = value.surfaceOffset, parentId = value.parentId, parentT = value.parentT, parentSide = value.parentSide, parentOffset = value.parentOffset, anchorLinks=CopyLinks(value.anchorLinks) }; Rebuild(); }
  public string AnchorTarget(int index) { if(data.anchorLinks!=null)foreach(var link in data.anchorLinks)if(link!=null && link.pointIndex==index)return link.targetId;return null; }
  public void SetAnchorTarget(int index,string targetId) { if(index<0 || index>=Count)return;if(data.anchorLinks==null)data.anchorLinks=new List<AnchorLink>();data.anchorLinks.RemoveAll(x=>x==null || x.pointIndex==index);if(!string.IsNullOrEmpty(targetId))data.anchorLinks.Add(new AnchorLink{pointIndex=index,targetId=targetId}); }
  public Vector3 WorldPoint(int index) => transform.TransformPoint(Point(index)+Vector3.up*data.surfaceOffset);
  void Awake() { Rebuild(); }
  public Vector3 Evaluate(float t) {
   if (Count < 2) return Vector3.zero;
   float u = Mathf.Clamp01(t) * (Count - 1); int i = Mathf.Min(Count - 2, Mathf.FloorToInt(u)); u -= i;
   var a = data.points[i]; var b = data.points[i+1];
   var ta = (data.points[Mathf.Min(i+1, Count-1)] - data.points[Mathf.Max(i-1,0)]) / (i == 0 ? 3f : 6f);
   var tb = (data.points[Mathf.Min(i+2, Count-1)] - data.points[i]) / (i+1 == Count-1 ? 3f : 6f);
   float v=1-u; return v*v*v*a + 3*v*v*u*(a+ta) + 3*v*u*u*(b-tb) + u*u*u*b + Vector3.up*data.surfaceOffset;
  }
  internal void ConfigureJunction(bool linked, Vector3 extension, List<BoardwalkMeshBuilder.Opening> next) {
   if(isSlide)return;
   bool changed=HasLinkedParent!=linked || (junctionExtension-extension).sqrMagnitude>.000001f || openings.Count!=next.Count;
   if(!changed)for(int i=0;i<next.Count;i++)if(openings[i].side!=next[i].side || Mathf.Abs(openings[i].t-next[i].t)>.0001f || Mathf.Abs(openings[i].halfLength-next[i].halfLength)>.001f){changed=true;break;}
   if(!changed)return;
   HasLinkedParent=linked;junctionExtension=extension;openings.Clear();openings.AddRange(next);Rebuild();
  }
  internal void ConfigureAnchorEnds(bool start,bool end) {
   if(isSlide)return;
   var first=Evaluate(.01f)-Evaluate(0);first.y=0;if(first.sqrMagnitude<.000001f)first=Vector3.forward;first.Normalize();
   var last=Evaluate(1)-Evaluate(.99f);last.y=0;if(last.sqrMagnitude<.000001f)last=Vector3.forward;last.Normalize();
   float length=Mathf.Min(1.5f,data.width*.5f+.1f);var a=start?-first*length:Vector3.zero;var b=end?last*length:Vector3.zero;
   if(HasStartAnchor==start && HasEndAnchor==end && (startAnchorExtension-a).sqrMagnitude<.000001f && (endAnchorExtension-b).sqrMagnitude<.000001f)return;
   HasStartAnchor=start;HasEndAnchor=end;startAnchorExtension=a;endAnchorExtension=b;Rebuild();
  }
  public void Rebuild() {
   if (data == null || data.points == null || data.points.Count < 2) return;
   if(!isSlide) {
    if(!mesh)mesh=new Mesh{name="Boardwalk visual"};
    if(!collisionMesh)collisionMesh=new Mesh{name="Boardwalk collision"};
    var renderer=GetComponent<MeshRenderer>();var fallback=renderer.sharedMaterial;
    int count=boardwalkMaterials!=null && boardwalkMaterials.Length>0 ? boardwalkMaterials.Length : 1;
    var materials=new Material[count+1];for(int i=0;i<count;i++)materials[i]=boardwalkMaterials!=null && i<boardwalkMaterials.Length && boardwalkMaterials[i] ? boardwalkMaterials[i] : fallback;
    materials[count]=ropeMaterial ? ropeMaterial : fallback;renderer.sharedMaterials=materials;
    BoardwalkMeshBuilder.Build(this,mesh,collisionMesh,count,HasLinkedParent?junctionExtension:startAnchorExtension,endAnchorExtension,openings);
    GetComponent<MeshFilter>().sharedMesh=mesh;var hit=GetComponent<MeshCollider>();hit.sharedMesh=null;hit.sharedMesh=collisionMesh;Changed?.Invoke();return;
   }
   int segments = Mathf.Clamp((Count-1)*20,20,620);
   var verts = new List<Vector3>((segments+1)*4); var uv = new List<Vector2>((segments+1)*4); var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
   for (int i=0; i<=segments; i++) {
    float t=i/(float)segments; var p=Evaluate(t); var tangent=Evaluate(Mathf.Min(1,t+.001f))-Evaluate(Mathf.Max(0,t-.001f)); tangent.y=0;
    if (tangent.sqrMagnitude<.000001f) tangent=Vector3.forward;
    var side=Vector3.Cross(Vector3.up,tangent.normalized)*data.width*.5f;
    float rim=isSlide ? .38f : .10f;
    verts.Add(p-side+Vector3.up*rim); verts.Add(p-side); verts.Add(p+side); verts.Add(p+side+Vector3.up*rim);
    for(int j=0;j<4;j++) uv.Add(new Vector2(j/3f,t*segments*.15f));
    if(i==0)continue;
    int a=(i-1)*4,b=i*4;
    for(int j=0;j<3;j++) { var tri=triangles[j==1?0:1]; tri.Add(a+j); tri.Add(b+j); tri.Add(b+j+1); tri.Add(a+j); tri.Add(b+j+1); tri.Add(a+j+1); }
   }
   // The raised sides are visible from inside and outside the flume.
   for(int i=1;i<=segments;i++)for(int j=0;j<=2;j+=2) {
    int a=(i-1)*4+j,b=i*4+j,n=verts.Count;
    verts.Add(verts[a]);verts.Add(verts[b]);verts.Add(verts[b+1]);verts.Add(verts[a+1]);
    uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
    var tri=triangles[1];tri.Add(n);tri.Add(n+2);tri.Add(n+1);tri.Add(n);tri.Add(n+3);tri.Add(n+2);
   }
   if (isSlide) {
    var top=data.points[0]+Vector3.up*data.surfaceOffset; var forward=Evaluate(.01f)-top; forward.y=0; if(forward.sqrMagnitude<.0001f)forward=Vector3.forward; forward.Normalize();
    var side=Vector3.Cross(Vector3.up,forward)*data.width*.5f; float height=Mathf.Max(0,top.y); int steps=Mathf.Clamp(Mathf.CeilToInt(height/.22f),1,60);
    for(int i=0;i<steps;i++) {
     float t=(i+1f)/steps, next=(i+2f)/steps; var a=top-forward*(1-t)*2-Vector3.up*(1-t)*height; var b=top-forward*(1-next)*2-Vector3.up*(1-t)*height;
     int n=verts.Count; verts.Add(a-side);verts.Add(b-side);verts.Add(b+side);verts.Add(a+side);
     uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
     var tri=triangles[2];tri.Add(n);tri.Add(n+1);tri.Add(n+2);tri.Add(n);tri.Add(n+2);tri.Add(n+3);
    }
   }
   if (!mesh) { mesh = new Mesh { name="Independent building curve" }; mesh.MarkDynamic(); }
   else mesh.Clear();
   mesh.SetVertices(verts); mesh.SetUVs(0,uv); mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i); mesh.RecalculateNormals(); mesh.RecalculateBounds();
   var slideRenderer=GetComponent<MeshRenderer>(); var slideFallback=slideRenderer.sharedMaterial;
   slideRenderer.sharedMaterials=new[]{slideSurfaceMaterial?slideSurfaceMaterial:slideFallback,slideSideMaterial?slideSideMaterial:slideFallback,slideStepMaterial?slideStepMaterial:slideFallback};
   GetComponent<MeshFilter>().sharedMesh=mesh; var collider=GetComponent<MeshCollider>(); collider.sharedMesh=null; collider.sharedMesh=mesh;
   Changed?.Invoke();
  }
  void OnDestroy() { if (mesh) Destroy(mesh); if(collisionMesh)Destroy(collisionMesh); }
 }
}
