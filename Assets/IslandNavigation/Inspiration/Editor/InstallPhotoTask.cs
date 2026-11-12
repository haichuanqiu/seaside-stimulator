using System;
using System.Linq;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Inspiration.Editor {
 public static class InstallPhotoTask {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity";
  [MenuItem("Tools/Coral Bay/Configure House Photo")]
  public static void Install(){
   var scene=SceneManager.GetSceneByPath(ScenePath);if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save the IslandNavigation scene first.");
   var view=UnityEngine.Object.FindFirstObjectByType<IslandView>(FindObjectsInactive.Include);if(!view || !view.walkInPlayer || !view.walkInPage)throw new InvalidOperationException("Walk In is not configured.");
   var inspiration=view.page.GetComponentInChildren<InspirationPanel>(true);if(!inspiration || inspiration.rows.Length<2)throw new InvalidOperationException("Inspiration panel missing.");
   if(view.GetComponent<PhotoTaskController>())throw new InvalidOperationException("House photo already configured.");
   ConfigureHouses("Assets/IslandNavigation/Art/SavedIslandLayout.prefab",true);
   ConfigureHouses("Assets/IslandNavigation/IslandBuilding/Prefabs/house.prefab",false);
   ConfigureHouses("Assets/IslandNavigation/CoralConstruction/Content/SeaviewVilla.prefab",false);
   var controller=view.gameObject.AddComponent<PhotoTaskController>();controller.player=view.walkInPlayer;controller.inspirations=inspiration;
   var controls=Box(view.walkInPage.transform,"Photo Controls",new Vector2(1,1),new Vector2(-20,-20),new Vector2(210,58),new Color(.05f,.28f,.3f,.9f));controller.controls=controls;
   var start=Button(controls.transform,"Start","开始拍摄  [C]",new Vector2(0,0),new Vector2(210,58));controller.startButton=start;UnityEventTools.AddPersistentListener(start.onClick,controller.StartPhoto);
   var frame=Box(view.walkInPage.transform,"Photo Frame",new Vector2(.5f,.5f),Vector2.zero,new Vector2(900,500),new Color(0,0,0,0));frame.GetComponent<Image>().raycastTarget=false;controller.frame=frame;
   foreach(var edge in new[]{new Vector2(0,1),new Vector2(0,0)}){var bar=Box(frame.transform,"Horizontal",edge,Vector2.zero,new Vector2(900,3),Color.white);bar.GetComponent<Image>().raycastTarget=false;}
   foreach(var edge in new[]{new Vector2(0,0),new Vector2(1,0)}){var bar=Box(frame.transform,"Vertical",edge,Vector2.zero,new Vector2(3,500),Color.white);bar.GetComponent<Image>().raycastTarget=false;}
   var prompt=Label(view.walkInPage.transform,"Photo Prompt","C 开始拍摄  ·  Tab 显示鼠标",new Vector2(.5f,0),new Vector2(0,80),new Vector2(620,65),16);controller.prompt=prompt;
   var row=inspiration.rows.First(r=>r.definition && r.definition.id=="three-houses");while(row.complete.onClick.GetPersistentEventCount()>0)UnityEventTools.RemovePersistentListener(row.complete.onClick,0);var label=row.complete.GetComponentInChildren<Text>(true);if(label)label.text="开始拍摄";UnityEventTools.AddPersistentListener(row.complete.onClick,view.BeginWalkIn);UnityEventTools.AddPersistentListener(row.complete.onClick,controller.StartPhoto);
   frame.SetActive(false);controls.SetActive(false);EditorUtility.SetDirty(view);EditorUtility.SetDirty(inspiration);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
  static void ConfigureHouses(string path,bool layout){
   var root=PrefabUtility.LoadPrefabContents(path);try{
    var candidates=layout?root.GetComponentsInChildren<Transform>(true).Where(t=>{var b=t.GetComponent("BuildingItem");return b && new SerializedObject(b).FindProperty("kind").stringValue=="house";}).ToArray():new[]{root.transform};
    if(candidates.Length!=(layout?6:1))throw new InvalidOperationException("Unexpected house count: "+path+" "+candidates.Length);
    foreach(var t in candidates)if(!t.GetComponent<PhotoSubject>())t.gameObject.AddComponent<PhotoSubject>();PrefabUtility.SaveAsPrefabAsset(root,path);
   }finally{PrefabUtility.UnloadPrefabContents(root);}
  }
  static GameObject Box(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,Color color){var g=new GameObject(name,typeof(RectTransform),typeof(Image));g.transform.SetParent(parent,false);var r=(RectTransform)g.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;g.GetComponent<Image>().color=color;return g;}
  static Text Label(Transform parent,string name,string text,Vector2 anchor,Vector2 pos,Vector2 size,int fontSize){var g=new GameObject(name,typeof(RectTransform),typeof(Text));g.transform.SetParent(parent,false);var r=(RectTransform)g.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;var label=g.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.text=text;label.color=Color.white;label.alignment=TextAnchor.MiddleCenter;label.fontSize=fontSize;label.raycastTarget=false;return label;}
  static Button Button(Transform parent,string name,string text,Vector2 pos,Vector2 size){var go=Box(parent,name,new Vector2(0,1),pos,size,new Color(.08f,.45f,.47f,1));Label(go.transform,"Text",text,new Vector2(.5f,.5f),Vector2.zero,size,17);var b=go.AddComponent<Button>();b.targetGraphic=go.GetComponent<Image>();return b;}
 }
}
