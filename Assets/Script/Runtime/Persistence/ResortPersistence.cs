using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string Snapshot(){
  SyncOwnedTransforms();SyncGraphTransforms();SyncYachtItem();ReconcileSceneHierarchy();sceneHierarchy.Validate();
  var layout=new Layout{version=4,hierarchy=sceneHierarchy,yachtRoute=yachtRoute,hotbar=new List<int>(walkHotbar),hotbarSlot=walkSlot};
  foreach(var placed in objects)layout.items.Add(placed.data);
  return JsonUtility.ToJson(layout,true);
 }
 void Remember(){history.Push(Snapshot());}
 void Restore(string json){
  ClearSliderAnchorCapture();
  pendingKeyAnchors.Clear();
  if(walkMode)ExitWalk();
  var layout=JsonUtility.FromJson<Layout>(json);
  if(layout==null||layout.items==null)throw new Exception("布局文件无效");
  foreach(var item in layout.items)if(item.kind<0||item.kind>=ResortItemCatalog.Count||item.scale<=0)throw new Exception("布局包含无效物品");
  foreach(var item in layout.items)if(item.kind==ResortContentLibrary.PlayerAssemblyId){if(item.assembly==null)throw new Exception("自制预设缺少组合数据");AssemblyProtocol.Parse(AssemblyProtocol.Json(item.assembly));}
  if(layout.version>=3){if(layout.hierarchy==null)throw new Exception("布局缺少层级数据");layout.hierarchy.Validate();}
  LoadWalkHotbar(layout);
  if(layout.yachtRoute!=null&&layout.yachtRoute.points!=null&&layout.yachtRoute.points.Count>=2){yachtRoute=layout.yachtRoute;yachtLeg=1;yachtSailing=false;yachtKey=0;}
  foreach(var placed in objects)Destroy(placed.go);
  yacht=null;yachtHelmLabel=null;
  objects.Clear();houseMatrices.Clear();houseRotations.Clear();selected=null;CloseSpecialEditor();
  restoringLayout=true;
  try{
   // Owners precede their independent children; saved ownership and IDs are retained.
   foreach(var item in layout.items)if(IsContainer(item.kind))AddSavedItem(item);
   foreach(var item in layout.items)if(!IsContainer(item.kind))AddSavedItem(item);
  }finally{restoringLayout=false;}
  if(layout.version<3){EnsureMarina();EnsureYachtItem();}SyncMarinaBerth();RefreshYachtLine();
  EnsureAllHouseEntrances(layout.version<2);
  foreach(var placed in objects)InitializeFloors(placed);
  if(layout.version<2)UpgradeDemoBoardwalks();
  RestoreSceneHierarchy(layout.version>=3?layout.hierarchy:null);
 }
 void AddSavedItem(Item item){Add(item.kind,item.position,item.rotation,item.scale,item.windows,item.blocks,item);}
 void SaveLayout(string success){
  try{File.WriteAllText(savePath,Snapshot());message=success;}
  catch(Exception exception){message=exception.Message;}
 }
 void LoadSavedLayout(){
  try{
   if(!File.Exists(savePath)){message="还没有保存的布局";return;}
   var json=File.ReadAllText(savePath);Remember();Cancel();Restore(json);message="布局已读取";
  }catch(Exception exception){message=exception.Message;}
 }
}
}
