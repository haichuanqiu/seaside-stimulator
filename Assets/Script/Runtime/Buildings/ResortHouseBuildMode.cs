using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool houseBuildMode;
 string houseBuildOwner;
 Vector2 houseBuildBlockScroll;

 bool KeepDuringHouseBuild(Placed item){
  if(item==null)return false;
  return item.data.kind==31||item.data.kind==4||item.data.kind==19||item.data.kind==30||
   StructuralItem(item)||IsRoof(item.data.kind);
 }
 void EnterHouseBuildMode(){
  var house=CurrentHouse();if(house==null||!IsBuilding(house.data))return;
  var root=PlacedNode(house.data.uid);var removal=new List<Placed>();
  foreach(var item in objects){
   if(item==house||KeepDuringHouseBuild(item))continue;
   var node=PlacedNode(item.data.uid);
   bool belongs=item.data.owner==house.data.uid||root!=null&&node!=null&&sceneHierarchy.Descendant(node.id,root.id);
   if(belongs)removal.Add(item);
  }
  bool changed=removal.Count>0||house.data.windows.Count>0||house.data.interiorWalls.Any(wall=>wall.openings!=null&&wall.openings.Count>0);
  if(changed)Remember();
  house.data.windows.Clear();
  foreach(var wall in house.data.interiorWalls)wall.openings?.Clear();
  house.data.aiBlueprintFixtures="";house.data.aiBlueprintFixtureState="";
  foreach(var item in removal){
   var node=PlacedNode(item.data.uid);if(node!=null){
    var ids=sceneHierarchy.nodes.Where(n=>sceneHierarchy.Descendant(n.id,node.id)).Select(n=>n.id).ToHashSet();
    sceneHierarchy.nodes.RemoveAll(n=>ids.Contains(n.id));
   }
   objects.Remove(item);if(item.go){item.go.SetActive(false);Destroy(item.go);}
  }
  sceneHierarchy.Invalidate();RebuildHouseEnvelope(house);InitializeFloors(house);ReconcileSceneHierarchy();
  houseBuildMode=true;houseBuildOwner=house.data.uid;houseBuildBlockScroll=Vector2.zero;
  SelectBuildStorey(house,Mathf.Clamp(activeLevel,0,ActualLayers(house.data).Count-1));
  message=changed?"已进入建房模式并清理门窗与软装 · Ctrl+Z 可恢复":"已进入建房模式 · 当前没有需要清理的软装";
 }
 void ExitHouseBuildMode(){
  var house=FindItem(houseBuildOwner);houseBuildMode=false;houseBuildOwner=null;lastBuildBlock=null;
  if(house!=null){NavigateToPlacedItem(house);message="已完成建房 · 可继续布置门窗和家具";}
 }
 void SelectBuildStorey(Placed house,int index){
  selectedBlock=null;SetStoreyEditorView(index);houseBuildBlockScroll=Vector2.zero;
  var blocks=BuildStoreyBlocks(house);if(blocks.Count>0)SelectRoomBlock(blocks[0]);
 }
 List<RoomBlock> BuildStoreyBlocks(Placed house){
  var layers=ActualLayers(house.data);if(layers.Count==0)return new List<RoomBlock>();
  int id=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)].id;
  return house.data.blocks.FindAll(b=>b.storey==id);
 }
 void AddBlankBuildStorey(){
  var house=CurrentHouse();if(house==null)return;AddStorey();
  message="已增加空白楼层 · 点击“摆放新体块”开始搭建";
 }
 void CopyBuildStoreyUp(){
  var house=CurrentHouse();if(house==null)return;var source=BuildStoreyBlocks(house);
  if(source.Count==0){AddBlankBuildStorey();return;}
  if(house.data.blocks.Count+source.Count>24){message="复制后会超过每栋房屋 24 个体块的上限";return;}
  Remember();var layers=ActualLayers(house.data);var from=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)];
  int id=1;foreach(var layer in layers)id=Mathf.Max(id,layer.id+1);
  float y=RoofHeight(house.data);house.data.storeys.Add(new Storey{id=id,height=y});float delta=y-from.height;
  foreach(var block in source)house.data.blocks.Add(new RoomBlock{uid=Guid.NewGuid().ToString("N"),name=block.name,storey=id,origin=block.origin+Vector3.up*delta,size=block.size,rotation=block.rotation});
  RebuildHouseEnvelope(house);InitializeFloors(house);SelectBuildStorey(house,layers.Count);
  message="已复制本层体块到新楼层 · 可直接调整或继续扩建";
 }
 void DuplicateBuildBlock(RoomBlock source){
  var house=CurrentHouse();if(house==null||source==null||house.data.blocks.Count>=24)return;
  Remember();var right=source.Orientation*Vector3.right;
  var copy=new RoomBlock{uid=Guid.NewGuid().ToString("N"),name=source.name,storey=source.storey,origin=source.origin+right*(source.size.x+1),size=source.size,rotation=source.rotation};
  house.data.blocks.Add(copy);RebuildHouseEnvelope(house);InitializeFloors(house);SelectRoomBlock(copy);
  message="已复制体块到旁边 · 拖动或调整参数即可";
 }
 void DrawHouseBuildSidebar(){
  float h=Screen.height/UIScale;var house=FindItem(houseBuildOwner);
  if(house==null||room!=house.go){houseBuildMode=false;DrawSceneSidebar();return;}
  GUI.Label(new Rect(27,164,220,42),"建房模式 · "+CurrentLayerName,small);
  if(GUI.Button(new Rect(26,211,219,34),"完成建房，返回房屋",button)){ExitHouseBuildMode();return;}
  GUI.Label(new Rect(27,258,218,25),"楼层",small);var layers=ActualLayers(house.data);
  float floorsHeight=Mathf.Min(126,Mathf.Ceil(layers.Count/2f)*39);
  for(int i=0;i<layers.Count;i++){
   var old=GUI.backgroundColor;GUI.backgroundColor=i==activeLevel?new Color(.25f,.65f,.58f):LayerColor(layers[i].id);
   if(GUI.Button(new Rect(26+(i%2)*110,286+(i/2)*39,105,33),LayerName(layers[i],i),button))SelectBuildStorey(house,i);
   GUI.backgroundColor=old;
  }
  float y=286+floorsHeight;
  if(GUI.Button(new Rect(26,y,105,33),"增加空白层",button))AddBlankBuildStorey();
  if(GUI.Button(new Rect(136,y,109,33),"复制本层到新层",button))CopyBuildStoreyUp();y+=43;
  if(GUI.Button(new Rect(26,y,219,35),"摆放新的房间体块",button)){blockOffset=0;ChooseBlock();}y+=45;
  var blocks=BuildStoreyBlocks(house);GUI.Label(new Rect(27,y,218,25),"本层房间体块 · "+blocks.Count,small);y+=28;
  float listHeight=Mathf.Max(80,h-y-206);
  houseBuildBlockScroll=GUI.BeginScrollView(new Rect(26,y,225,listHeight),houseBuildBlockScroll,new Rect(0,0,204,Mathf.Max(listHeight,blocks.Count*42)));
  for(int i=0;i<blocks.Count;i++){
   var old=GUI.backgroundColor;GUI.backgroundColor=blocks[i]==selectedBlock?new Color(.25f,.65f,.58f):old;
   string label=(blocks[i]==selectedBlock?"● ":"")+BlockName(blocks[i])+"  "+blocks[i].size.x.ToString("0.#")+"×"+blocks[i].size.z.ToString("0.#");
   if(GUI.Button(new Rect(0,i*42,201,36),label,button))SelectRoomBlock(blocks[i]);GUI.backgroundColor=old;
  }GUI.EndScrollView();
  float actions=h-166;
  GUI.enabled=selectedBlock!=null;
  if(GUI.Button(new Rect(26,actions,105,33),"复制选中体块",button))DuplicateBuildBlock(selectedBlock);
  if(GUI.Button(new Rect(136,actions,109,33),"删除选中体块",button))Delete();GUI.enabled=true;
  GUI.Label(new Rect(28,h-124,216,72),"模式内只处理楼层和房间体块\n已保留平台、屋顶、楼梯与硬结构\n门窗和软装可在完成后重新布置",small);
 }
}
}
