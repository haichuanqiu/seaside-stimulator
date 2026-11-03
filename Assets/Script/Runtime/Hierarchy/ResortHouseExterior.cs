using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool SelectedExteriorDeck=>selectedFloor&&selected!=null&&selected.data.kind==0&&HouseExteriorSurface(selectedFloor);
 void TransformExteriorDeck(Placed house,Vector3 delta,Vector2 ratio){
  var state=StructureState(house,selectedFloor.storey,true);state.offset+=house.go.transform.InverseTransformVector(delta);state.scaleX*=ratio.x;state.scaleZ*=ratio.y;
  ApplyExteriorStructure(house);RefreshCutaway();RefreshFloorVisuals();NegativeSpaceSystem.Refresh();
 }
 Vector3 HouseExteriorPosition(Placed house)=>house.go.transform.TransformPoint(house.data.baseFloorOffset+StructureState(house,house.data.baseStorey,true).offset);
 void TransformHouseExterior(Placed house,Vector3 delta,Vector2 ratio){
  var pivot=house.go.transform.InverseTransformPoint(HouseExteriorPosition(house));
  foreach(var state in house.data.structures)if(state.outdoor){var point=house.data.baseFloorOffset+state.offset;state.offset+=new Vector3((point.x-pivot.x)*(ratio.x-1),0,(point.z-pivot.z)*(ratio.y-1))+house.go.transform.InverseTransformVector(delta);state.scaleX*=ratio.x;state.scaleZ*=ratio.y;}
  foreach(var item in objects)if(item!=house&&IsHouseExteriorMember(item,house)){
   GroupResizeRules.Apply(item.data,house.go.transform.localToWorldMatrix,pivot,ratio,true);item.data.position+=delta;
   item.go.transform.SetPositionAndRotation(item.data.position,Quaternion.Euler(0,item.data.rotation,0));item.go.transform.localScale=ItemScale(item.data);InitializeFloors(item);
  }
  ApplyExteriorStructure(house);RecordGraphTransforms();RefreshCutaway();RefreshFloorVisuals();NegativeSpaceSystem.Refresh();
 }
 bool houseExteriorView;string exteriorPlacementOwner;
 bool HouseExteriorScopeActive=>houseExteriorView&&selectionDepth==SelectionDepth.Area&&CurrentHouse()?.data.kind==0;
 bool BrowsingHouseExterior {get{if(houseExteriorView&&preview&&CurrentHouse()?.data.kind==0)return true;if(HouseExteriorScopeActive)return true;if(selectionDepth!=SelectionDepth.Item)return false;var node=SceneEditorSelection(GraphNode(hierarchySelection));return ParentSceneNodeLocation(node)?.scope==EditorScope.HouseExterior;}}
 Placed ExteriorContextOwner(){var pending=FindItem(exteriorPlacementOwner);if(pending!=null)return pending;for(var location=CurrentEditorLocation();location!=null;location=ParentEditorLocation(location))if(location.scope==EditorScope.HouseExterior)return FindItem(GraphNode(location.node)?.placedUid);return null;}
 bool IsHouseExteriorMember(Placed item,Placed house){
  if(item==null||house==null)return false;var scope=GraphNode("house-scope:"+house.data.uid+":exterior");return scope!=null&&sceneHierarchy.Descendant(PlacedNode(item.data.uid)?.id,scope.id);
 }
 static bool HouseExteriorSurface(FloorMembership surface)=>surface&&!surface.itemMember&&(surface.name=="Deck"||surface.name=="Deck seam");
 List<ChildEntry> HouseExteriorChildren(Placed house){
  var root=HouseScopeNode(house,true);var result=new List<ChildEntry>();if(root==null)return result;
  foreach(var node in SceneEditorChildren(root.id))result.Add(new ChildEntry{node=node,item=FindItem(node.placedUid),label=node.name});
  foreach(var surface in house.go.GetComponentsInChildren<FloorMembership>(true))if(HouseExteriorSurface(surface)&&!surface.name.Contains("seam"))result.Add(new ChildEntry{surface=surface,label="海上地板"});return result;
 }
 void SetHouseExteriorEditorView(){
  var owner=CurrentHouse();if(owner==null||owner.data.kind!=0)return;
  parentRoomBlock=null;Cancel();houseExteriorView=true;outdoorArea=false;selected=owner;selectionDepth=SelectionDepth.Area;floorPreview=false;interior=false;browseCatalog=false;childrenScroll=Vector2.zero;
  activeLevel=Mathf.Max(0,Layers(owner.data).FindIndex(s=>s.id==owner.data.baseStorey));height=FurnitureHeight;RefreshCutaway();RefreshFloorVisuals();message="房屋室外 · 与各楼层同级";
 }
 void AssignHouseExterior(Placed item,Placed owner,bool navigate=true){
  ReconcileSceneHierarchy();var node=PlacedNode(item.data.uid);var parent=HouseScopeNode(owner,true);if(node==null||parent==null||owner.data.kind!=0)return;
  ReparentGraphNode(node.id,parent.id);if(navigate)NavigateToPlacedItem(item);
 }
 void AssignItemStorey(Placed item,Placed owner,int storey){
  ReconcileSceneHierarchy();var node=PlacedNode(item.data.uid);var parent=HouseScopeNode(owner,false,storey);if(node!=null&&parent!=null)ReparentGraphNode(node.id,parent.id);
  item.data.storey=storey;BindHierarchyOwners();InitializeFloors(item);NavigateToPlacedItem(item);
 }
 bool DrawHouseExteriorInspector(float x){
  if(!HouseExteriorScopeActive||preview)return false;var owner=CurrentHouse();var count=HouseExteriorChildren(owner).Count;
  GUI.Label(new Rect(x,240,190,80),"房屋室外\n"+(count==0?"这里还没有物品":"包含 "+count+" 个物品或层级"),small);
  var position=HouseExteriorPosition(owner);var next=position;
  for(int row=0;row<3;row++){int axis=row==0?0:row==1?2:1;GUI.Label(new Rect(x,330+row*70,190,24),(axis==0?"横向 X":axis==2?"纵向 Z":"高度 Y")+"  "+position[axis].ToString("F2"),small);next[axis]=FineSlider(new Rect(x,358+row*70,185,20),position[axis],-250,250,false,PositionAnchors(axis),"exterior:"+owner.data.uid+":"+axis);}
  if((next-position).sqrMagnitude>.0000001f){BeginParameterChange();TransformHouseExterior(owner,next-position,Vector2.one);}
  DrawHierarchyRepositionButton(new Rect(x,550,190,34));
  GUI.Label(new Rect(x,600,190,110),"在左侧新增室外物品\n也可在物品的“所属”中选择室外\n室外独立于各楼层",small);return true;
 }
}
}

