using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[Serializable] public class BezierKey {
 public Vector3 position,inTangent,outTangent;
 public string uid;public BezierAnchorBinding binding=new BezierAnchorBinding();
 public BezierKey(Vector3 p,Vector3 tangent){position=p;inTangent=-tangent;outTangent=tangent;}
}
public class BezierBoardwalk:MonoBehaviour {
 Mesh generated,railMesh;static Material rope,posts;
 static Material[] plankPalette;
 public static List<BezierKey> Default(float length=-1){var keys=YachtConfiguration.Copy(ResortContentLibrary.Current.Get(4).template).bezierKeys;if(length>0){float extent=Mathf.Abs(keys[keys.Count-1].position.z-keys[0].position.z);float ratio=length/Mathf.Max(.001f,extent);foreach(var key in keys){key.position.z*=ratio;key.inTangent.z*=ratio;key.outTangent.z*=ratio;}}return keys;}
 public static Vector3 Point(BezierKey a,BezierKey b,float t){float u=1-t;return u*u*u*a.position+3*u*u*t*(a.position+a.outTangent)+3*u*t*t*(b.position+b.inTangent)+t*t*t*b.position;}
 public static GameObject Create(List<BezierKey> keys,float width){var root=new GameObject("贝塞尔木栈道");root.AddComponent<BezierBoardwalk>().Rebuild(keys,width);return root;}
 public void Rebuild(List<BezierKey> keys,float width){
  foreach(Transform child in transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}if(generated)Destroy(generated);if(railMesh)Destroy(railMesh);
  if(keys==null||keys.Count<2)return;
  var samples=new List<Vector3>();
  for(int k=0;k<keys.Count-1;k++){
   var a=keys[k];var b=keys[k+1];float estimate=a.outTangent.magnitude+Vector3.Distance(a.position+a.outTangent,b.position+b.inTangent)+b.inTangent.magnitude;
   int count=Mathf.Clamp(Mathf.CeilToInt(estimate/.35f),4,256);
   for(int i=k==0?0:1;i<=count;i++)samples.Add(Point(a,b,i/(float)count));
  }
  var palette=GetPlankPalette();
  var random=new System.Random(104);
  var vertices=new List<Vector3>();var uv=new List<Vector2>();var plankEdges=new List<Vector2>();
  var triangles=new List<int>[palette.Length];
  for(int i=0;i<triangles.Length;i++)triangles[i]=new List<int>();
  var left=new List<Vector3>();var right=new List<Vector3>();
  for(int i=0;i<samples.Count;i++){var tangent=samples[Mathf.Min(i+1,samples.Count-1)]-samples[Mathf.Max(0,i-1)];tangent.y=0;if(tangent.sqrMagnitude<.00001f)tangent=Vector3.forward;var side=Vector3.Cross(Vector3.up,tangent.normalized)*width/2;left.Add(samples[i]-side+Vector3.up*.27f);right.Add(samples[i]+side+Vector3.up*.27f);}
  Action<Vector3,Vector3,Vector3,Vector3,int,bool> quad=(a,b,c,d,slot,isPlank)=>{int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});var edge=isPlank?Vector2.up:Vector2.zero;plankEdges.AddRange(new[]{edge,edge+Vector2.right,edge+Vector2.right,edge});triangles[slot].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});};
  var down=Vector3.down*.24f;
  for(int i=0;i<samples.Count-1;i++){
   quad(left[i],left[i+1],right[i+1],right[i],random.Next(palette.Length),true);
   quad(right[i]+down,right[i+1]+down,left[i+1]+down,left[i]+down,0,false);
   quad(left[i]+down,left[i+1]+down,left[i+1],left[i],0,false);
   quad(right[i],right[i+1],right[i+1]+down,right[i]+down,0,false);
  }
  int last=left.Count-1;quad(left[0],right[0],right[0]+down,left[0]+down,0,false);quad(right[last],left[last],left[last]+down,right[last]+down,0,false);
  generated=new Mesh{name="Bezier boardwalk ribbon",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};generated.SetVertices(vertices);generated.SetUVs(0,uv);generated.SetUVs(3,plankEdges);generated.subMeshCount=triangles.Length;
  for(int i=0;i<triangles.Length;i++)generated.SetTriangles(triangles[i],i);
  generated.RecalculateNormals();generated.RecalculateBounds();
  var deck=new GameObject("Bezier deck");deck.transform.SetParent(transform,false);deck.AddComponent<MeshFilter>().sharedMesh=generated;
  var renderer=deck.AddComponent<MeshRenderer>();renderer.sharedMaterials=palette;deck.AddComponent<MeshCollider>().sharedMesh=generated;
  bool flat=true;foreach(var key in keys)if(Mathf.Abs(key.position.y-keys[0].position.y)>.001f||Mathf.Abs(key.inTangent.y)>.001f||Mathf.Abs(key.outTangent.y)>.001f)flat=false;
  if(flat)deck.AddComponent<CuttableSolid>();
  AddPilings(left,right,palette[0]);
  AddRopeRail(left,right);
 }
 void AddPilings(List<Vector3> left,List<Vector3> right,Material material){
  const float minSpacing=1.25f;
  int end=left.Count-1;
  var stations=new List<int>{0,end};
  bool TooClose(Vector3 a,Vector3 b){
   var delta=a-b;
   return delta.x*delta.x+delta.z*delta.z<minSpacing*minSpacing;
  }
  // Reserve both ends before placing any intermediate pairs.
  int stride=Mathf.Max(1,Mathf.CeilToInt(end/11f));
  for(int i=stride;i<end;i+=stride){
   if(stations.Exists(j=>TooClose(left[i],left[j])||TooClose(right[i],right[j])))continue;
   stations.Add(i);
  }
  foreach(int station in stations){
   ResortGeometry.Part(transform,"Piling",left[station]+Vector3.down*1.8f,new Vector3(.2f,3.6f,.2f),material);
   ResortGeometry.Part(transform,"Piling",right[station]+Vector3.down*1.8f,new Vector3(.2f,3.6f,.2f),material);
  }
 }
 static Material[] GetPlankPalette(){
  if(plankPalette!=null)return plankPalette;
  var source=ResortContentLibrary.Current.Material(4,"Bezier deck",0);
  plankPalette=new Material[7];
  plankPalette[0]=source;
  var light=ResortContentLibrary.Current.Material(4,"Bezier deck",1);
  plankPalette[1]=light ? light : source;
  for(int i=2;i<plankPalette.Length;i++){
   var shade=Resources.Load<Material>("Resort/Boardwalk Shade "+i);
   plankPalette[i]=shade ? shade : source;
  }
  return plankPalette;
 }
 void AddRopeRail(List<Vector3> left,List<Vector3> right){
  if(!rope)rope=ResortGeometry.Mat("#F4EDDC",.12f);
  if(!posts)posts=GetPlankPalette()[0];
  var vertices=new List<Vector3>();
  var normals=new List<Vector3>();
  var triangles=new List<int>();
  float distance=0,nextPost=.55f;
  Vector3 previousLeft=default,previousRight=default;
  bool hasPrevious=false;
  for(int i=1;i<left.Count;i++){
   float length=Vector3.Distance((left[i-1]+right[i-1])*.5f,(left[i]+right[i])*.5f);
   if(length<.001f)continue;
   while(nextPost<=distance+length){
    float t=(nextPost-distance)/length;
    var a=Vector3.Lerp(left[i-1],left[i],t);
    var b=Vector3.Lerp(right[i-1],right[i],t);
    var inset=(b-a).normalized*.09f;
    a+=inset;b-=inset;
    AddRailPost(a);AddRailPost(b);
    if(hasPrevious){AddRopeSpan(previousLeft,a,vertices,normals,triangles);AddRopeSpan(previousRight,b,vertices,normals,triangles);}
    previousLeft=a;previousRight=b;hasPrevious=true;
    nextPost+=1.65f;
   }
   distance+=length;
  }
  if(vertices.Count==0)return;
  railMesh=new Mesh{name="Rope railing",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
  railMesh.SetVertices(vertices);
  railMesh.SetNormals(normals);
  railMesh.SetTriangles(triangles,0);
  var rail=new GameObject("Sagging rope");
  rail.transform.SetParent(transform,false);
  rail.AddComponent<MeshFilter>().sharedMesh=railMesh;
  rail.AddComponent<MeshRenderer>().sharedMaterial=rope;
 }
 void AddRailPost(Vector3 position){
  var post=ResortGeometry.Part(transform,"Rope rail post",position+Vector3.up*.39f,new Vector3(.135f,.78f,.135f),posts);
  var collider=post.GetComponent<Collider>();
  collider.enabled=false;
  Destroy(collider);
 }
 static void AddRopeSpan(Vector3 start,Vector3 end,List<Vector3> vertices,List<Vector3> normals,List<int> triangles){
  const int segments=8,sides=8;
  var delta=end-start;
  var side=Vector3.Cross(Vector3.up,delta).normalized;
  if(side.sqrMagnitude<.001f)return;
  int first=vertices.Count;
  for(int ring=0;ring<=segments;ring++){
   float t=ring/(float)segments;
   var center=Vector3.Lerp(start,end,t)+Vector3.up*(.69f-.64f*t*(1-t));
   var tangent=(delta+Vector3.up*(.64f*(2*t-1))).normalized;
   var up=Vector3.Cross(tangent,side);
   for(int i=0;i<sides;i++){
    float angle=2*Mathf.PI*i/sides;
    var normal=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);
    vertices.Add(center+normal*.021f);
    normals.Add(normal);
    if(ring==segments)continue;
    int a=first+ring*sides+i;
    int b=first+ring*sides+(i+1)%sides;
    triangles.Add(a);triangles.Add(b);triangles.Add(a+sides);
    triangles.Add(b);triangles.Add(b+sides);triangles.Add(a+sides);
   }
  }
 }
  void OnDestroy(){if(generated)Destroy(generated);if(railMesh)Destroy(railMesh);}
}
}
