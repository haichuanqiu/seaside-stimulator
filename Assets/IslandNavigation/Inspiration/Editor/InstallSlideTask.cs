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
 public static class InstallSlideTask {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity";
  [MenuItem("Tools/Coral Bay/Configure Slide Inspiration")]
  public static void Install(){
   var scene=SceneManager.GetSceneByPath(ScenePath);if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save IslandNavigation first.");
   var view=UnityEngine.Object.FindFirstObjectByType<IslandView>(FindObjectsInactive.Include);var photo=view?view.GetComponent<PhotoTaskController>():null;
   if(!view || !photo || !photo.inspirations || !view.walkInPlayer)throw new InvalidOperationException("Walk In inspiration is not configured.");
   var slide=view.GetComponent<SlideInspirationController>();if(!slide)slide=view.gameObject.AddComponent<SlideInspirationController>();slide.player=view.walkInPlayer;slide.inspirations=photo.inspirations;slide.photo=photo;slide.prompt=photo.prompt;
   var row=photo.inspirations.rows.First(r=>r.definition && r.definition.id=="slide-to-sea");while(row.complete.onClick.GetPersistentEventCount()>0)UnityEventTools.RemovePersistentListener(row.complete.onClick,0);var label=row.complete.GetComponentInChildren<Text>(true);if(label)label.text="开始录制";UnityEventTools.AddPersistentListener(row.complete.onClick,view.BeginWalkIn);UnityEventTools.AddPersistentListener(row.complete.onClick,slide.StartRecording);
   EditorUtility.SetDirty(slide);EditorUtility.SetDirty(photo.inspirations);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
  }
 }
}
