using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace Seaside {
public static class NegativeSpaceTriggerTools {
 public static object ConvertPresets(){
  int count=0;foreach(int id in new[]{1,3,22,30}){string path=AssetDatabase.GetAssetPath(ResortContentLibrary.Current.Visual(id));var root=PrefabUtility.LoadPrefabContents(path);try{foreach(var source in root.GetComponentsInChildren<NegativeSpaceSource>(true)){if(!source.triggerVolume){NegativeSpaceColliderShape.AttachBox(source);count++;}}PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
  AssetDatabase.SaveAssets();EditorApplication.delayCall+=()=>EditorUtility.RequestScriptReload();return new{converted=count,presets=new[]{1,3,22,30},originalProfilesPreserved=true};
 }
 public static object Check(){
  var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();GameObject root=null,slab=null;
  try{
   root=new GameObject("Trigger cut check");UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);root.transform.position=new Vector3(-10000,0,-10000);
   var child=new GameObject("Editable trigger");child.transform.SetParent(root.transform,false);child.transform.localRotation=Quaternion.Euler(0,31,0);var box=child.AddComponent<BoxCollider>();box.isTrigger=true;box.center=new Vector3(.7f,0,.2f);box.size=new Vector3(2,.2f,3);
   var source=root.AddComponent<NegativeSpaceSource>();source.triggerVolume=box;source.axis=CutAxis.Y;
   slab=GameObject.CreatePrimitive(PrimitiveType.Cube);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(slab,scene);slab.transform.position=root.transform.position;slab.transform.localScale=new Vector3(10,1,10);var solid=slab.AddComponent<CuttableSolid>();solid.axis=CutAxis.Y;var sources=new List<NegativeSpaceSource>{source};
   solid.Rebuild(sources);float first=solid.RemainingArea;if(!solid.HasCut)throw new Exception("Trigger did not cut a thicker slab");int signature=source.Signature();box.size=new Vector3(3,.2f,4);if(source.Signature()==signature)throw new Exception("Collider size change did not invalidate the cut");solid.Rebuild(sources);if(solid.RemainingArea>=first-.01f)throw new Exception("Growing trigger did not grow the hole");
   box.enabled=false;solid.Rebuild(sources);if(solid.HasCut)throw new Exception("Disabling trigger did not restore floor");box.enabled=true;box.isTrigger=false;solid.Rebuild(sources);if(solid.HasCut)throw new Exception("Physical collider was incorrectly accepted as trigger");box.isTrigger=true;
   child.transform.localPosition=Vector3.up*3;solid.Rebuild(sources);if(solid.HasCut)throw new Exception("Elevated trigger still cuts a disconnected floor");child.transform.localPosition=Vector3.zero;
   UnityEngine.Object.DestroyImmediate(box);var sphere=child.AddComponent<SphereCollider>();sphere.isTrigger=true;sphere.radius=1;source.triggerVolume=sphere;solid.Rebuild(sources);if(!solid.HasCut||source.Contours[0].points.Count<16)throw new Exception("Sphere footprint failed");
   UnityEngine.Object.DestroyImmediate(sphere);var capsule=child.AddComponent<CapsuleCollider>();capsule.isTrigger=true;capsule.radius=.5f;capsule.height=3;capsule.direction=0;source.triggerVolume=capsule;solid.Rebuild(sources);if(!solid.HasCut||Mathf.Abs(source.ContactDepth-1)>.001f)throw new Exception("Capsule directional footprint failed");
   return new{boxResize=true,childRotationAndCenter=true,thickSlab=true,disableRestores=true,triggerRequired=true,heightContact=true,sphere=true,capsule=true,sceneUntouched=true};
  }finally{if(slab)UnityEngine.Object.DestroyImmediate(slab);if(root)UnityEngine.Object.DestroyImmediate(root);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);}
 }
}
}
