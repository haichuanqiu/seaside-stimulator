using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class LagoonPalace {
 public const string Key="lagoon-palace";
 static Material thatch;
 public static ResortEditor.Item Definition()=>ResortContentLibrary.Current.DefaultItem(17);
 public static GameObject Create()=>ResortContentLibrary.Current.CreateVisual(17);
 public static GameObject CreatePart(int kind)=>ResortContentLibrary.Current.CreateVisual(kind);
 public static GameObject CreateRoof(Vector3 shape,int corners,bool layered){if(!thatch)thatch=ResortContentLibrary.Current.Visual(18).GetComponentInChildren<Renderer>().sharedMaterial;var root=new GameObject("预设茅草屋顶");Hip(root.transform,Vector3.zero,shape.x,shape.z,shape.y,corners,!layered);return root;}
 static void Hip(Transform t,Vector3 center,float width,float depth,float height,int corners=8,bool solid=false){
  var go=new GameObject("Palace thatch roof");go.transform.SetParent(t,false);go.transform.localPosition=center;var spec=go.AddComponent<RoofGeometrySpec>();spec.shape=new Vector3(width,height,depth);spec.corners=corners;spec.layered=!solid;var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
  var rim=new List<Vector3>();if(corners==6){for(int i=0;i<6;i++){float a=i*Mathf.PI/3;rim.Add(new Vector3(Mathf.Cos(a)*width/2,0,Mathf.Sin(a)*depth/2));}}else{float x=width/2,z=depth/2,c=Mathf.Min(width,depth)*.16f;rim.AddRange(new[]{new Vector3(-x+c,0,-z),new Vector3(x-c,0,-z),new Vector3(x,0,-z+c),new Vector3(x,0,z-c),new Vector3(x-c,0,z),new Vector3(-x+c,0,z),new Vector3(-x,0,z-c),new Vector3(-x,0,-z+c)});}
  int tiers=solid?1:12;for(int tier=0;tier<tiers;tier++){float low=tier/(float)tiers,high=(tier+1)/(float)tiers;for(int i=0;i<rim.Count;i++){var a=Vector3.Lerp(rim[i],Vector3.up*height,low);var b=Vector3.Lerp(rim[(i+1)%rim.Count],Vector3.up*height,low);var c=Vector3.Lerp(rim[(i+1)%rim.Count],Vector3.up*height,high);var d=Vector3.Lerp(rim[i],Vector3.up*height,high);if(!solid){a+=rim[i].normalized*.045f;b+=rim[(i+1)%rim.Count].normalized*.045f;}int k=vertices.Count;vertices.AddRange(new[]{a,d,c,b});uv.AddRange(new[]{new Vector2(i,low*4),new Vector2(i,high*4),new Vector2(i+1,high*4),new Vector2(i+1,low*4)});triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});}}
  if(solid)for(int i=0;i<rim.Count;i++){int k=vertices.Count;vertices.AddRange(new[]{Vector3.zero,rim[i],rim[(i+1)%rim.Count]});uv.AddRange(new[]{Vector2.zero,Vector2.zero,Vector2.zero});triangles.AddRange(new[]{k,k+1,k+2});}var mesh=new Mesh{name="Layered palm hip roof"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=thatch;go.AddComponent<MeshCollider>().sharedMesh=mesh;
 }
}
}
