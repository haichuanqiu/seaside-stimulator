using System;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Inspiration.Editor {
 public static class InstallWalkInInspiration {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity";
  [MenuItem("Tools/Coral Bay/Configure Walk In Inspirations")]
  public static void Install(){
   var scene=SceneManager.GetSceneByPath(ScenePath);if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save the IslandNavigation scene first.");
   var view=UnityEngine.Object.FindFirstObjectByType<IslandView>(FindObjectsInactive.Include);var photo=view?view.GetComponent<PhotoTaskController>():null;
   if(!view || !photo || !photo.inspirations || !photo.controls || !view.page)throw new InvalidOperationException("Walk In and inspiration systems must be configured first.");
   var panel=photo.inspirations.panel;if(!panel)throw new InvalidOperationException("Inspiration panel missing.");
   panel.transform.SetParent(view.page.transform.parent,false);panel.transform.SetAsLastSibling();
   if(!photo.controls.transform.Find("Inspiration")){
    var go=new GameObject("Inspiration",typeof(RectTransform),typeof(Image),typeof(Button));go.transform.SetParent(photo.controls.transform,false);
    var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(-225,0);rect.sizeDelta=new Vector2(215,58);var image=go.GetComponent<Image>();image.color=new Color(.08f,.45f,.47f,1);
    var textObj=new GameObject("Text",typeof(RectTransform),typeof(Text));textObj.transform.SetParent(go.transform,false);var tr=(RectTransform)textObj.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=Vector2.zero;tr.offsetMax=Vector2.zero;var text=textObj.GetComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.text="灵感  [I]";text.fontSize=17;text.color=Color.white;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
    var button=go.GetComponent<Button>();button.targetGraphic=image;UnityEventTools.AddPersistentListener(button.onClick,photo.OpenInspirations);
   }
   EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }
 }
}
