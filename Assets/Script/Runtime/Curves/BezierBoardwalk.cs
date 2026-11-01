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
 Mesh generated;static Material timber,planks;
 public static List<BezierKey> Default(float length=-1){var keys=YachtConfiguration.Copy(ResortContentLibrary.Current.Get(4).template).bezierKeys;if(length>0){float extent=Mathf.Abs(keys[keys.Count-1].position.z-keys[0].position.z);float ratio=length/Mathf.Max(.001f,extent);foreach(var key in keys){key.position.z*=ratio;key.inTangent.z*=ratio;key.outTangent.z*=ratio;}}return keys;}
 public static Vector3 Point(BezierKey a,BezierKey b,float t){float u=1-t;return u*u*u*a.position+3*u*u*t*(a.position+a.outTangent)+3*u*t*t*(b.position+b.inTangent)+t*t*t*b.position;}
 public static GameObject Create(List<BezierKey> keys,float width){var root=new GameObject("贝塞尔木栈道");root.AddComponent<BezierBoardwalk>().Rebuild(keys,width);return root;}
 public void Rebuild(List<BezierKey> keys,float width){
  foreach(Transform child in transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}if(generated)Destroy(generated);
  if(keys==null||keys.Count<2)return;
  var samples=new List<Vector3>();
  for(int k=0;k<keys.Count-1;k++){
   var a=keys[k];var b=keys[k+1];float estimate=a.outTangent.magnitude+Vector3.Distance(a.position+a.outTangent,b.position+b.inTangent)+b.inTangent.magnitude;
   int count=Mathf.Clamp(Mathf.CeilToInt(estimate/.35f),4,256);
   for(int i=k==0?0:1;i<=count;i++)samples.Add(Point(a,b,i/(float)count));
  }
  var vertices=new List<Vector3>();var triangles=new List<int>();var alternate=new List<int>();var uv=new List<Vector2>();
  var left=new List<Vector3>();var right=new List<Vector3>();
  for(int i=0;i<samples.Count;i++){var tangent=samples[Mathf.Min(i+1,samples.Count-1)]-samples[Mathf.Max(0,i-1)];tangent.y=0;if(tangent.sqrMagnitude<.00001f)tangent=Vector3.forward;var side=Vector3.Cross(Vector3.up,tangent.normalized)*width/2;left.Add(samples[i]-side+Vector3.up*.27f);right.Add(samples[i]+side+Vector3.up*.27f);}
  Action<Vector3,Vector3,Vector3,Vector3,bool> quad=(a,b,c,d,light)=>{int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});var target=light?alternate:triangles;target.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});};
  var down=Vector3.down*.24f;
  for(int i=0;i<samples.Count-1;i++){
   quad(left[i],left[i+1],right[i+1],right[i],i%2==0);
   quad(right[i]+down,right[i+1]+down,left[i+1]+down,left[i]+down,false);
   quad(left[i]+down,left[i+1]+down,left[i+1],left[i],false);
   quad(right[i],right[i+1],right[i+1]+down,right[i]+down,false);
  }
  int last=left.Count-1;quad(left[0],right[0],right[0]+down,left[0]+down,false);quad(right[last],left[last],left[last]+down,right[last]+down,false);
  generated=new Mesh{name="Bezier boardwalk ribbon",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};generated.SetVertices(vertices);generated.SetUVs(0,uv);generated.subMeshCount=2;generated.SetTriangles(triangles,0);generated.SetTriangles(alternate,1);generated.RecalculateNormals();generated.RecalculateBounds();
  var deck=new GameObject("Bezier deck");deck.transform.SetParent(transform,false);deck.AddComponent<MeshFilter>().sharedMesh=generated;
  if(!timber)timber=ResortContentLibrary.Current.Material(4,"Bezier deck",0);if(!planks)planks=ResortContentLibrary.Current.Material(4,"Bezier deck",1);
  var renderer=deck.AddComponent<MeshRenderer>();renderer.sharedMaterials=new[]{timber,planks};deck.AddComponent<MeshCollider>().sharedMesh=generated;
  bool flat=true;foreach(var key in keys)if(Mathf.Abs(key.position.y-keys[0].position.y)>.001f||Mathf.Abs(key.inTangent.y)>.001f||Mathf.Abs(key.outTangent.y)>.001f)flat=false;
  if(flat)deck.AddComponent<CuttableSolid>();
  for(int i=0;i<samples.Count;i+=Mathf.Max(1,Mathf.CeilToInt(samples.Count/12f)))for(int s=-1;s<=1;s+=2){var p=s<0?left[i]:right[i];ResortGeometry.Part(transform,"Piling",p+Vector3.down*1.8f,new Vector3(.2f,3.6f,.2f),renderer.sharedMaterials[0]);}
 }
 void OnDestroy(){if(generated)Destroy(generated);}
}
}
