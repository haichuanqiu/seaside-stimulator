using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoralItemWorkshop.Editor {
 [InitializeOnLoad]
 public static class WorkshopSceneSetup {
  const string ScenePath="Assets/IslandNavigation/CoralItemWorkshop/ItemWorkshop.unity";
  static WorkshopSceneSetup(){EditorSceneManager.sceneOpened+=OnSceneOpened;}
  static void OnSceneOpened(Scene scene,OpenSceneMode mode){if(scene.path==ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.delayCall+=ItemWorkshop.ShowWindow;}
  [MenuItem("Tools/Coral Construction/创建物品工作室场景")]
  public static void Create(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode first.");
   if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))return;
   var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
   try{
    SceneManager.SetActiveScene(scene);
    var camera=new GameObject("预览相机");var c=camera.AddComponent<Camera>();camera.tag="MainCamera";camera.transform.SetPositionAndRotation(new Vector3(12,10,-14),Quaternion.LookRotation(new Vector3(-12,-8,14)));c.clearFlags=CameraClearFlags.Skybox;
    var sun=new GameObject("工作室灯光");var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;sun.transform.rotation=Quaternion.Euler(48,-35,0);
    var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.name="工作台地面";floor.transform.localScale=new Vector3(5,1,5);
    if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Could not save workshop scene.");
   }finally{if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
  }
 }
}
