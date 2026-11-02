using System;
using System.Collections.Generic;
using System.IO;
using Clipper2Lib;
using UnityEditor;
using UnityEngine;
namespace Seaside {
public static class PoolNegativeSpaceTools {
 const double Precision=100000;
 static MeshFilter Water(GameObject root){foreach(var f in root.GetComponentsInChildren<MeshFilter>(true))if(f.name=="Pool water")return f;throw new Exception("Pool water mesh missing");}
 static List<Vector3[]> TopTriangles(GameObject root){
  var filter=Water(root);var mesh=filter.sharedMesh;var vertices=mesh.vertices;var indices=mesh.triangles;var result=new List<Vector3[]>();var matrix=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;float top=mesh.bounds.max.y;
  for(int i=0;i<indices.Length;i+=3){var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];if(Mathf.Abs(a.y-top)>.0001f||Mathf.Abs(b.y-top)>.0001f||Mathf.Abs(c.y-top)>.0001f)continue;result.Add(new[]{matrix.MultiplyPoint3x4(a),matrix.MultiplyPoint3x4(b),matrix.MultiplyPoint3x4(c)});}return result;
 }
 public static object Build(){
  const string folder="Assets/Data/NegativeSpace";Directory.CreateDirectory(folder);AssetDatabase.Refresh();int contours=0;
  foreach(int id in new[]{1,22}){
   string prefabPath=AssetDatabase.GetAssetPath(ResortContentLibrary.Current.Visual(id));var root=PrefabUtility.LoadPrefabContents(prefabPath);
   try{
    var caps=new Paths64();float top=float.MinValue,bottom=float.MaxValue;
    foreach(var triangle in TopTriangles(root)){var path=new Path64();foreach(var point in triangle){path.Add(new Point64((long)Math.Round(point.x*Precision),(long)Math.Round(point.z*Precision)));top=Mathf.Max(top,point.y);}if(Clipper.Area(path)<0)path.Reverse();if(Math.Abs(Clipper.Area(path))>.1)caps.Add(path);}
    foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){var matrix=root.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;foreach(var point in filter.sharedMesh.vertices)bottom=Mathf.Min(bottom,matrix.MultiplyPoint3x4(point).y);}
    var outline=Clipper.Union(caps,FillRule.NonZero);if(outline.Count==0)throw new Exception("Pool water outline is empty: "+id);
    string profilePath=folder+"/Pool"+id+".asset";var profile=AssetDatabase.LoadAssetAtPath<NegativeSpaceProfile>(profilePath);if(!profile){profile=ScriptableObject.CreateInstance<NegativeSpaceProfile>();AssetDatabase.CreateAsset(profile,profilePath);}
    profile.axis=CutAxis.Y;profile.contactDepth=Mathf.Max(.2f,top-bottom+.12f);profile.contours.Clear();
    foreach(var path in outline){var contour=new CutContour();foreach(var point in path)contour.points.Add(new Vector2((float)(point.X/Precision),(float)(point.Y/Precision)));profile.contours.Add(contour);}contours+=profile.contours.Count;EditorUtility.SetDirty(profile);
    var child=root.transform.Find("Pool negative space");if(!child){child=new GameObject("Pool negative space").transform;child.SetParent(root.transform,false);}child.localPosition=Vector3.up*((top+bottom)/2);child.localRotation=Quaternion.identity;child.localScale=Vector3.one;
    var source=child.GetComponent<NegativeSpaceSource>()??child.gameObject.AddComponent<NegativeSpaceSource>();source.profile=profile;source.axis=CutAxis.Y;source.excludedRoot=root.transform;
    PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
   }finally{PrefabUtility.UnloadPrefabContents(root);}
  }AssetDatabase.SaveAssets();EditorApplication.delayCall+=()=>EditorUtility.RequestScriptReload();return new{pools=new[]{1,22},contours,verticalThroughCut=true,ownBasinExcluded=true};
 }
 static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
 static bool CapContains(Mesh mesh,Vector2 point,bool top){var vertices=mesh.vertices;var indices=mesh.triangles;float y=top?mesh.bounds.max.y:mesh.bounds.min.y;for(int i=0;i<indices.Length;i+=3){var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];if(Mathf.Abs(a.y-y)>.0001f||Mathf.Abs(b.y-y)>.0001f||Mathf.Abs(c.y-y)>.0001f)continue;var p=new Vector2(a.x,a.z);var q=new Vector2(b.x,b.z);var r=new Vector2(c.x,c.z);float x=Cross(q-p,point-p),z=Cross(r-q,point-q),w=Cross(p-r,point-r);if(x>=-.000001f&&z>=-.000001f&&w>=-.000001f||x<=.000001f&&z<=.000001f&&w<=.000001f)return true;}return false;}
 public static object Check(){
  var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();int checkedPools=0;
  try{foreach(int id in new[]{1,22}){
   var root=UnityEngine.Object.Instantiate(ResortContentLibrary.Current.Visual(id));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);GameObject slab=null;
   try{
    root.transform.SetPositionAndRotation(new Vector3(-10000,0,-10000),Quaternion.Euler(0,37,0));root.transform.localScale=new Vector3(1.2f,.8f,1.1f);
    var source=root.GetComponentInChildren<NegativeSpaceSource>();if(!source||source.Axis!=CutAxis.Y||source.excludedRoot!=root.transform||source.Contours.Count==0)throw new Exception("Pool negative space is not configured: "+id);
    if(id==22&&source.Contours[0].points.Count<8)throw new Exception("Curved pool was replaced with a rectangle");
    slab=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(slab,scene);slab.transform.position=root.transform.position;slab.transform.localScale=new Vector3(16,.8f,12);var solid=slab.AddComponent<CuttableSolid>();solid.axis=CutAxis.Y;solid.Rebuild(new List<NegativeSpaceSource>{source});
    if(!solid.HasCut||solid.RemainingArea>=1)throw new Exception("Pool did not remove an overlapping slab: "+id);
    var triangle=TopTriangles(root)[0];var localPoint=(triangle[0]+triangle[1]+triangle[2])/3;var sample=slab.transform.InverseTransformPoint(root.transform.TransformPoint(localPoint));var mesh=slab.GetComponent<MeshFilter>().sharedMesh;
    if(CapContains(mesh,new Vector2(sample.x,sample.z),true)||CapContains(mesh,new Vector2(sample.x,sample.z),false))throw new Exception("Pool opening does not penetrate both slab caps: "+id);
    var basin=root.transform.Find(id==1?"Pool floor":"Pool basin");var self=basin.GetComponent<CuttableSolid>()??basin.gameObject.AddComponent<CuttableSolid>();self.axis=CutAxis.Y;self.Rebuild(new List<NegativeSpaceSource>{source});if(self.HasCut)throw new Exception("Pool removed its own basin: "+id);
    root.transform.position+=Vector3.up*10;solid.Rebuild(new List<NegativeSpaceSource>{source});if(solid.HasCut)throw new Exception("Moving pool away did not restore the slab: "+id);checkedPools++;
   }finally{if(slab)UnityEngine.Object.DestroyImmediate(slab);UnityEngine.Object.DestroyImmediate(root);}
  }}finally{UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
  return new{pools=checkedPools,curvedProfile=true,rotatedAndScaled=true,fullPenetration=true,basinPreserved=true,restoration=true,sceneUntouched=true};
 }
}
}
