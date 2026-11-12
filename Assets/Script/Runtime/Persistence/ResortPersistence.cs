using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string Snapshot(){
  foreach(var placed in objects)if(placed.go){ItemSystem.CaptureForSave(placed.go,placed.data);}
  SyncOwnedTransforms();SyncGraphTransforms();SyncYachtItem();ReconcileSceneHierarchy();sceneHierarchy.Validate();
  return JsonUtility.ToJson(CreateGroupDocument(),true);
 }
 void Remember(){history.Push(Snapshot());}
 void Restore(string json){
  var layout=ReadLayout(json);
  // Keep a recoverable copy until every object in the replacement has loaded.
  string previous=objects.Count>0?Snapshot():null;
  try{RestoreCore(layout);}
  catch(Exception error){
   if(previous!=null){
    try{RestoreCore(ReadLayout(previous));}
    catch(Exception rollback){throw new AggregateException(global::Seaside.LocalizedText.Get("f2e43f40011a55a8"),error,rollback);}
   }
   throw;
  }
 }
 Layout ReadLayout(string json){
  var layout=JsonUtility.FromJson<Layout>(json);
  if(layout==null||layout.root==null)throw new Exception(global::Seaside.LocalizedText.Get("7d2b3aa45da14998"));
  ReadGroupDocument(layout);
  foreach(var item in layout.items)if(item.kind<0||item.kind>=ItemSystem.Count||item.scale<=0)throw new Exception(global::Seaside.LocalizedText.Get("e43aede7025752be"));
  foreach(var item in layout.items)if(item.kind==ResortContentLibrary.PlayerAssemblyId&&item.generator!="primitive")throw new Exception(global::Seaside.LocalizedText.Get("4242a7b5ef2f9713"));
  layout.hierarchy.Validate();
  return layout;
 }
 void RestoreCore(Layout layout){
  ClearSliderAnchorCapture();
  pendingKeyAnchors.Clear();
  if(walkMode)ExitWalk();
  LoadWalkHotbar(layout);
  if(layout.yachtRoute!=null&&layout.yachtRoute.points!=null&&layout.yachtRoute.points.Count>=2){draftYachtRoute=layout.yachtRoute;yachtKey=0;}
  foreach(var placed in objects)Destroy(placed.go);
  yacht=null;yachtHelmLabel=null;
  objects.Clear();houseMatrices.Clear();houseRotations.Clear();selected=null;CloseSpecialEditor();
  restoringLayout=true;
  try{
   // Owners precede their independent children; saved ownership and IDs are retained.
   foreach(var item in layout.items)if(IsContainer(item))AddSavedItem(item);
   foreach(var item in layout.items)if(!IsContainer(item))AddSavedItem(item);
  }finally{restoringLayout=false;}
  SyncMarinaBerth();RefreshYachtLine();
  foreach(var placed in objects)InitializeFloors(placed);
  RestoreSceneHierarchy(layout.hierarchy);
 }
 void AddSavedItem(Item item){Add(item.kind,item.position,item.rotation,item.scale,item.windows,item.blocks,item);}
 void SaveLayout(string success){
  try{var json=Snapshot();var temp=savePath+".tmp";File.WriteAllText(temp,json);if(File.Exists(savePath))File.Replace(temp,savePath,savePath+".bak");else File.Move(temp,savePath);message=success;}
  catch(Exception exception){message=exception.Message;}
 }
 void LoadSavedLayout(){
  try{
   if(!File.Exists(savePath)){message=global::Seaside.LocalizedText.Get("aea0bdd782c872a3");return;}
   var json=File.ReadAllText(savePath);Remember();Cancel();Restore(json);message=global::Seaside.LocalizedText.Get("4a0eacd3121204d6");
  }catch(Exception exception){message=exception.Message;}
 }
}
}
