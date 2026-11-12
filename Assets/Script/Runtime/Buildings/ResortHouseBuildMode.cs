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
  message=changed?global::Seaside.LocalizedText.Get("d6c987099175ce89"):global::Seaside.LocalizedText.Get("177057d41cf945dc");
 }
 void ExitHouseBuildMode(){
  var house=FindItem(houseBuildOwner);houseBuildMode=false;houseBuildOwner=null;lastBuildBlock=null;
  if(house!=null){NavigateToPlacedItem(house);message=global::Seaside.LocalizedText.Get("7e897afc63e9eff4");}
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
  message=global::Seaside.LocalizedText.Get("7a13d9e3b8c0745f");
 }
 void CopyBuildStoreyUp(){
  var house=CurrentHouse();if(house==null)return;var source=BuildStoreyBlocks(house);
  if(source.Count==0){AddBlankBuildStorey();return;}
  if(house.data.blocks.Count+source.Count>24){message=global::Seaside.LocalizedText.Get("0519d4b8248149c5");return;}
  Remember();var layers=ActualLayers(house.data);var from=layers[Mathf.Clamp(activeLevel,0,layers.Count-1)];
  int id=1;foreach(var layer in layers)id=Mathf.Max(id,layer.id+1);
  float y=RoofHeight(house.data);house.data.storeys.Add(new Storey{id=id,height=y});float delta=y-from.height;
  foreach(var block in source)house.data.blocks.Add(new RoomBlock{uid=Guid.NewGuid().ToString("N"),name=block.name,storey=id,origin=block.origin+Vector3.up*delta,size=block.size,rotation=block.rotation});
  RebuildHouseEnvelope(house);InitializeFloors(house);SelectBuildStorey(house,layers.Count);
  message=global::Seaside.LocalizedText.Get("e669db23bf260c57");
 }
 void DuplicateBuildBlock(RoomBlock source){
  var house=CurrentHouse();if(house==null||source==null||house.data.blocks.Count>=24)return;
  Remember();var right=source.Orientation*Vector3.right;
  var copy=new RoomBlock{uid=Guid.NewGuid().ToString("N"),name=source.name,storey=source.storey,origin=source.origin+right*(source.size.x+1),size=source.size,rotation=source.rotation};
  house.data.blocks.Add(copy);RebuildHouseEnvelope(house);InitializeFloors(house);SelectRoomBlock(copy);
  message=global::Seaside.LocalizedText.Get("e5af93e0b0e691e7");
 }
 void DrawHouseBuildSidebar(){
  float h=Screen.height/UIScale;var house=FindItem(houseBuildOwner);
  if(house==null||room!=house.go){houseBuildMode=false;DrawSceneSidebar();return;}
  GUI.Label(new Rect(27,164,220,42),global::Seaside.LocalizedText.Get("316534a4eb440bd4")+CurrentLayerName,small);
  if(GUI.Button(new Rect(26,211,219,34),global::Seaside.LocalizedText.Get("868683d56575acd6"),button)){ExitHouseBuildMode();return;}
  GUI.Label(new Rect(27,258,218,25),global::Seaside.LocalizedText.Get("ce3b386bd714e8be"),small);var layers=ActualLayers(house.data);
  float floorsHeight=Mathf.Min(126,Mathf.Ceil(layers.Count/2f)*39);
  for(int i=0;i<layers.Count;i++){
   var old=GUI.backgroundColor;GUI.backgroundColor=i==activeLevel?new Color(.25f,.65f,.58f):LayerColor(layers[i].id);
   if(GUI.Button(new Rect(26+(i%2)*110,286+(i/2)*39,105,33),LayerName(layers[i],i),button))SelectBuildStorey(house,i);
   GUI.backgroundColor=old;
  }
  float y=286+floorsHeight;
  if(GUI.Button(new Rect(26,y,105,33),global::Seaside.LocalizedText.Get("cf2895643da325b5"),button))AddBlankBuildStorey();
  if(GUI.Button(new Rect(136,y,109,33),global::Seaside.LocalizedText.Get("d70841af04976625"),button))CopyBuildStoreyUp();y+=43;
  if(GUI.Button(new Rect(26,y,219,35),global::Seaside.LocalizedText.Get("692e4033689e2819"),button)){blockOffset=0;ChooseBlock();}y+=45;
  var blocks=BuildStoreyBlocks(house);GUI.Label(new Rect(27,y,218,25),global::Seaside.LocalizedText.Get("9f9fe57e39ca777b")+blocks.Count,small);y+=28;
  float listHeight=Mathf.Max(80,h-y-206);
  houseBuildBlockScroll=GUI.BeginScrollView(new Rect(26,y,225,listHeight),houseBuildBlockScroll,new Rect(0,0,204,Mathf.Max(listHeight,blocks.Count*42)));
  for(int i=0;i<blocks.Count;i++){
   var old=GUI.backgroundColor;GUI.backgroundColor=blocks[i]==selectedBlock?new Color(.25f,.65f,.58f):old;
   string label=(blocks[i]==selectedBlock?"● ":"")+BlockName(blocks[i])+"  "+blocks[i].size.x.ToString("0.#")+"×"+blocks[i].size.z.ToString("0.#");
   if(GUI.Button(new Rect(0,i*42,201,36),label,button))SelectRoomBlock(blocks[i]);GUI.backgroundColor=old;
  }GUI.EndScrollView();
  float actions=h-166;
  GUI.enabled=selectedBlock!=null;
  if(GUI.Button(new Rect(26,actions,105,33),global::Seaside.LocalizedText.Get("d78504559f2b06d8"),button))DuplicateBuildBlock(selectedBlock);
  if(GUI.Button(new Rect(136,actions,109,33),global::Seaside.LocalizedText.Get("6a44c3ad1bbfbac6"),button))Delete();GUI.enabled=true;
  GUI.Label(new Rect(28,h-124,216,72),global::Seaside.LocalizedText.Get("cd26d74551890863"),small);
 }
}
}
