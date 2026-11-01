using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string Snapshot(){
  SyncOwnedTransforms();
  var layout=new Layout{hotbar=new List<int>(walkHotbar),hotbarSlot=walkSlot};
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
  LoadWalkHotbar(layout);
  foreach(var placed in objects)Destroy(placed.go);
  objects.Clear();houseMatrices.Clear();houseRotations.Clear();selected=null;ExitRoom();
  restoringLayout=true;
  try{
   // Owners precede their independent children; saved ownership and IDs are retained.
   foreach(var item in layout.items)if(IsContainer(item.kind))AddSavedItem(item);
   foreach(var item in layout.items)if(!IsContainer(item.kind))AddSavedItem(item);
  }finally{restoringLayout=false;}
  EnsureAllHouseEntrances();
  foreach(var placed in objects)InitializeFloors(placed);
  UpgradeDemoBoardwalks();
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
