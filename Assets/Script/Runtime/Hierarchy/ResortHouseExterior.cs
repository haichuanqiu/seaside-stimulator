using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool SelectedExteriorDeck=>selectedFloor&&selected!=null&&IsBuilding(selected.data)&&HouseExteriorSurface(selectedFloor);
 void TransformExteriorDeck(Placed house,Vector3 delta,Vector2 ratio){
  var state=StructureState(house,selectedFloor.storey,true);state.offset+=house.go.transform.InverseTransformVector(delta);state.scaleX*=ratio.x;state.scaleZ*=ratio.y;
  ApplyExteriorStructure(house);RefreshCutaway();RefreshFloorVisuals();RefreshPositionCuts();
 }
 Vector3 HouseExteriorPosition(Placed house)=>house.go.transform.TransformPoint(house.data.baseFloorOffset+StructureState(house,house.data.baseStorey,true).offset);
 void TransformHouseExterior(Placed house,Vector3 delta,Vector2 ratio){
  var pivot=house.go.transform.InverseTransformPoint(HouseExteriorPosition(house));
  foreach(var state in house.data.structures)if(state.outdoor){var point=house.data.baseFloorOffset+state.offset;state.offset+=new Vector3((point.x-pivot.x)*(ratio.x-1),0,(point.z-pivot.z)*(ratio.y-1))+house.go.transform.InverseTransformVector(delta);state.scaleX*=ratio.x;state.scaleZ*=ratio.y;}
  foreach(var item in objects)if(item!=house&&IsHouseExteriorMember(item,house)){
   GroupResizeRules.Apply(item.data,house.go.transform.localToWorldMatrix,pivot,ratio,true);item.data.position+=delta;
   item.go.transform.SetPositionAndRotation(item.data.position,Quaternion.Euler(0,item.data.rotation,0));item.go.transform.localScale=ItemScale(item.data);InitializeFloors(item);
  }
  ApplyExteriorStructure(house);RecordGraphTransforms();RefreshCutaway();RefreshFloorVisuals();RefreshPositionCuts();
 }
 bool houseExteriorView;string exteriorPlacementOwner;
 bool HouseExteriorScopeActive=>houseExteriorView&&selectionDepth==SelectionDepth.Area&&IsBuilding(CurrentHouse()?.data);
 bool BrowsingHouseExterior {get{if(houseExteriorView&&preview&&IsBuilding(CurrentHouse()?.data))return true;if(HouseExteriorScopeActive)return true;if(selectionDepth!=SelectionDepth.Item)return false;var node=SceneEditorSelection(GraphNode(hierarchySelection));return ParentSceneNodeLocation(node)?.scope==EditorScope.HouseExterior;}}
 Placed ExteriorContextOwner(){var pending=FindItem(exteriorPlacementOwner);if(pending!=null)return pending;for(var location=CurrentEditorLocation();location!=null;location=ParentEditorLocation(location))if(location.scope==EditorScope.HouseExterior)return FindItem(GraphNode(location.node)?.placedUid);return null;}
 bool IsHouseExteriorMember(Placed item,Placed house){
  if(item==null||house==null)return false;var scope=GraphNode("house-scope:"+house.data.uid+":exterior");return scope!=null&&sceneHierarchy.Descendant(PlacedNode(item.data.uid)?.id,scope.id);
 }
 static bool HouseExteriorSurface(FloorMembership surface)=>surface&&!surface.itemMember&&surface.exterior;
 List<ChildEntry> HouseExteriorChildren(Placed house){
  var root=HouseScopeNode(house,true);var result=new List<ChildEntry>();if(root==null)return result;
  foreach(var node in SceneEditorChildren(root.id))result.Add(new ChildEntry{node=node,item=FindItem(node.placedUid),label=node.name});
  foreach(var surface in house.go.GetComponentsInChildren<FloorMembership>(true))if(HouseExteriorSurface(surface)&&!surface.seam)result.Add(new ChildEntry{surface=surface,label=global::Seaside.LocalizedText.Get("566e4360391c6b50")});return result;
 }
 void SetHouseExteriorEditorView(){
  var owner=CurrentHouse();if(owner==null||!IsBuilding(owner.data))return;
  parentRoomBlock=null;Cancel();houseExteriorView=true;outdoorArea=false;selected=owner;selectionDepth=SelectionDepth.Area;floorPreview=false;interior=false;browseCatalog=false;childrenScroll=Vector2.zero;
  activeLevel=Mathf.Max(0,Layers(owner.data).FindIndex(s=>s.id==owner.data.baseStorey));height=FurnitureHeight;RefreshCutaway();RefreshFloorVisuals();message=global::Seaside.LocalizedText.Get("106bbf2015af5b52");
 }
 void AssignHouseExterior(Placed item,Placed owner,bool navigate=true){
  ReconcileSceneHierarchy();var node=PlacedNode(item.data.uid);var parent=HouseScopeNode(owner,true);if(node==null||parent==null||!IsBuilding(owner.data))return;
  ReparentGraphNode(node.id,parent.id);if(navigate)NavigateToPlacedItem(item);
 }
 void AssignItemStorey(Placed item,Placed owner,int storey){
  ReconcileSceneHierarchy();var node=PlacedNode(item.data.uid);var parent=HouseScopeNode(owner,false,storey);if(node!=null&&parent!=null)ReparentGraphNode(node.id,parent.id);
  item.data.storey=storey;BindHierarchyOwners();InitializeFloors(item);NavigateToPlacedItem(item);
 }
 bool DrawHouseExteriorInspector(float x){
  if(!HouseExteriorScopeActive||preview)return false;var owner=CurrentHouse();var count=HouseExteriorChildren(owner).Count;
  GUI.Label(new Rect(x,240,190,80),global::Seaside.LocalizedText.Get("d969713b1c2d8119")+(count==0?global::Seaside.LocalizedText.Get("199f80b66e7ba498"):global::Seaside.LocalizedText.Get("d027cac94e86f337")+count+global::Seaside.LocalizedText.Get("3ae88fc630b9234c")),small);
  var position=HouseExteriorPosition(owner);var next=position;
  for(int row=0;row<3;row++){int axis=row==0?0:row==1?2:1;GUI.Label(new Rect(x,330+row*70,190,24),(axis==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):axis==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed"))+"  "+position[axis].ToString("F2"),small);next[axis]=FineSlider(new Rect(x,358+row*70,185,20),position[axis],-250,250,false,PositionAnchors(axis),"exterior:"+owner.data.uid+":"+axis);}
  if((next-position).sqrMagnitude>.0000001f){BeginParameterChange();TransformHouseExterior(owner,next-position,Vector2.one);}
  DrawHierarchyRepositionButton(new Rect(x,550,190,34));
  GUI.Label(new Rect(x,600,190,110),global::Seaside.LocalizedText.Get("50f6c57f24311b4c"),small);return true;
 }
}
}

