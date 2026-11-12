using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector2 hierarchyInspectorScroll;
 static RoomBlock DefaultRoomBlock(Item item){var block=RoomBlock.Base();block.origin+=item.baseFloorOffset;block.storey=item.baseStorey;return block;}
 void ApplyLayerGeometryOffsets(Placed house){
  var baseState=house.go.GetComponent<LayerGeometryOffset>()??house.go.AddComponent<LayerGeometryOffset>();var delta=house.data.baseFloorOffset-baseState.applied;
  if(delta.sqrMagnitude>.00000001f){foreach(Transform child in house.go.transform)if(child.GetComponent<HouseExteriorPart>())child.localPosition+=delta;baseState.applied=house.data.baseFloorOffset;}
  foreach(var surface in house.go.GetComponentsInChildren<BuildingSurface>(true))if(surface.axis==1&&surface.sign>0){
   var state=surface.GetComponent<LayerGeometryOffset>()??surface.gameObject.AddComponent<LayerGeometryOffset>();surface.transform.localPosition+=house.data.roofLayerOffset-state.applied;state.applied=house.data.roofLayerOffset;
  }
 }
 int CurrentGroupLayer(Placed house)=>selectionDepth==SelectionDepth.Floor||StructureScope?Layers(house.data)[Mathf.Clamp(activeLevel,0,Layers(house.data).Count-1)].id:0;
 Vector3 GroupPosition(Placed house,int layer){
  if(HouseExteriorScopeActive)return HouseExteriorPosition(house);
  if(layer==0)return house.data.position;
  var layers=Layers(house.data);var definition=layers.Find(l=>l.id==layer);Vector3 center=layer==RoofStoreyId?house.data.roofLayerOffset:house.data.baseFloorOffset;int n=0;Vector3 sum=Vector3.zero;
  foreach(var block in house.data.blocks)if(block.storey==layer){sum+=block.origin;n++;}if(n>0)center=sum/n;
  center.y=definition!=null?definition.height:center.y;return house.go.transform.TransformPoint(center);
 }
 void MoveHierarchyGroup(Placed house,int layer,Vector3 delta){
  if(delta.sqrMagnitude<.00000001f)return;
  if(HouseExteriorScopeActive){TransformHouseExterior(house,delta,Vector2.one);return;}
  if(selectedBlock!=null){TransformRoomBlock(delta,Vector2.one);return;}
  if(StructureScope){TransformStructure(house,layer,delta,Vector2.one);return;}
  if(layer==0||house.data.kind==BoardwalkGroupKind){house.data.position+=delta;house.go.transform.position=house.data.position;SyncOwnedTransforms();return;}
  var local=house.go.transform.InverseTransformVector(delta);
  foreach(var child in objects)if(child.data.owner==house.data.uid&&child.data.storey==layer&&!IsHouseExteriorMember(child,house)){child.data.position+=delta;child.go.transform.position=child.data.position;}
  // Storeys carry their room volumes, walls, openings and independently placed contents.
  var movedWindows=new HashSet<WindowOpening>();
  foreach(var wall in house.go.GetComponentsInChildren<ResortWall>(true)){
   var tag=wall.GetComponent<FloorMembership>();if(!tag||tag.storey!=layer)continue;
   foreach(var opening in house.data.windows)if(!movedWindows.Contains(opening)&&opening.wall==wall.index&&wall.Center(opening).y>=-wall.height/2&&wall.Center(opening).y<wall.height/2){
    if(house.data.blocks.Count==0)continue;
    movedWindows.Add(opening);var before=wall.Center(opening);opening.anchor=house.go.transform.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(before.x,before.y,0)))+local;opening.anchored=true;
    var normal=house.go.transform.InverseTransformDirection(wall.transform.forward);opening.wall=BuildingGeometry.WallPlaneIndex(normal,opening.anchor);
   }
  }
  if(layer==RoofStoreyId)house.data.roofLayerOffset+=local;
  else{
   foreach(var block in house.data.blocks)if(block.storey==layer)block.origin+=local;foreach(var wall in house.data.interiorWalls)if(wall.storey==layer)wall.position+=local;
   if(house.data.roomPlanLoosePoints!=null)foreach(var point in house.data.roomPlanLoosePoints)if(point.storey==layer)point.position+=new Vector2(local.x,local.z);
   foreach(var storey in house.data.storeys)if(storey.id==layer)storey.height+=local.y;

  }
  var building=HouseBuilding(house);if(building)building.Initialize(house.data.blocks,house.data.windows,house.data.interiorWalls);
  InitializeFloors(house);var updated=Layers(house.data);activeLevel=Mathf.Max(0,updated.FindIndex(l=>l.id==layer));RefreshCutaway();RefreshFloorVisuals();
 }
 void DrawGroupPositionSliders(Placed house,float x,float y){
  int layer=CurrentGroupLayer(house);var position=GroupPosition(house,layer);var next=position;
  for(int row=0;row<3;row++){int axis=row==0?0:row==1?2:1;GUI.Label(new Rect(x,y+row*80,185,24),(axis==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):axis==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed"))+"  "+position[axis].ToString("F3")+" m",small);next[axis]=FineSlider(new Rect(x,y+row*80+30,185,20),position[axis],axis==1?-100:-250,axis==1?200:250,false,PositionAnchors(axis),"group:"+house.data.uid+":"+layer+":"+axis);}
  if((next-position).sqrMagnitude>.00000001f){BeginParameterChange();MoveHierarchyGroup(house,layer,next-position);}
 }
}
}
