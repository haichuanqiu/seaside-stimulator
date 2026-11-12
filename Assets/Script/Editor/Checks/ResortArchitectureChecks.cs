using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public static class ResortArchitectureChecks {
 static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
 public static object Run(){
  var coverage=new HashSet<int>();
  Require(ResortItemCatalog.Count>=34,"An existing item ID was removed");
  for(int section=0;section<ResortItemCatalog.EditorSections.Length;section++)foreach(int id in ResortItemCatalog.EditorSections[section]){
   var item=ResortItemCatalog.Get(id);Require(item!=null&&item.Id==id,"Invalid catalog item ID");
   Require((int)item.Section==section,"Catalog section mismatch");Require(coverage.Add(id),"Duplicate item across sections: "+id);
  }
  for(int id=0;id<ResortItemCatalog.Count;id++)Require(coverage.Contains(id)!=ResortItemCatalog.Has(id,ItemFeatures.Hidden),"Missing visible item: "+id);
  Require(ReferenceEquals(ResortGeometry.Names,ResortItemCatalog.Names),"Geometry names diverged from the catalog");
  foreach(var section in ResortItemCatalog.WalkSections)foreach(int id in section)Require(ResortItemCatalog.WalkAllowed(id)&&!ResortItemCatalog.Has(id,ItemFeatures.HousePreset),"Editor-only preset in walk inventory");
  foreach(int[] group in new[]{new[]{27,15,18},new[]{1,22},new[]{9,11},new[]{10,24},new[]{4,14,16,26},new[]{5,6,7,8,23,25},new[]{12,20,29}})foreach(int id in group)Require(ResortItemCatalog.Replacements(id).SequenceEqual(group),"Existing replacement behavior changed");
  Require(ResortItemCatalog.Names[0]==global::Seaside.LocalizedText.Get("339968029f48f8e4")&&ResortItemCatalog.Names[28]==global::Seaside.LocalizedText.Get("c27ff21507683ab6")&&ResortItemCatalog.Names[31]==global::Seaside.LocalizedText.Get("f090a2e43ec5219d"),"Persisted item IDs changed");
  Require(ResortItemCatalog.Get(29).OpeningWidth==1.3f&&ResortItemCatalog.Get(20).OpeningHeight==2.7f,"Wall-opening dimensions changed");
  var roofs=new HashSet<int>{15,18,27};var exterior=new HashSet<int>{15,16,18,21,24};var ground=new HashSet<int>{4,13,14,15,16,18,22,23,26,27,30,31};
  for(int id=0;id<34;id++){
   Require(ResortItemCatalog.Has(id,ItemFeatures.Roof)==roofs.Contains(id),"Roof behavior changed: "+id);
   Require(ResortItemCatalog.Has(id,ItemFeatures.ExteriorClip)==exterior.Contains(id),"Exterior clipping changed: "+id);
   Require(ResortItemCatalog.Has(id,ItemFeatures.GroundAnchored)==ground.Contains(id),"Placement anchoring changed: "+id);
   Require(ResortItemCatalog.WalkAllowed(id)==(id>0&&id!=17&&id!=28),"Saved hotbar eligibility changed: "+id);
  }
  Require(typeof(ResortEditor.Item).FullName=="Seaside.ResortEditor+Item"&&typeof(ResortEditor.Layout).FullName=="Seaside.ResortEditor+Layout","Serialized data type identities changed");
  var room=ResortRoomDefaults.Blocks()[0];var door=ResortRoomDefaults.FrontDoor(room);
  Require(door.door&&door.anchored&&Mathf.Abs(door.anchor.y-door.height/2-room.Min.y)<.00001f,"Default door is not flush with the floor");
  Require(door.wall==BuildingGeometry.PlaneIndex(2,-1,room.Min.z)&&door.width<room.size.x,"Default front door is not on the enclosing wall");
  var openingCase=new WindowOpening{wall=BuildingGeometry.PlaneIndex(2,-1,room.Min.z),anchor=new Vector3(room.origin.x,room.Min.y+1,room.Min.z)};
  Require(room.TryOpeningFace(openingCase,true,out int openingAxis,out int openingSign)&&openingAxis==2&&openingSign==-1,"Room opening must match its front face");
  openingCase.anchor.x=room.Max.x+1;
  Require(!room.TryOpeningFace(openingCase,true,out _,out _)&&room.TryOpeningFace(openingCase,false,out _,out _),"Single-room and whole-storey opening bounds must retain their different scopes");
  openingCase.anchor=new Vector3(room.Max.x,room.Min.y,room.origin.z);openingCase.wall=BuildingGeometry.PlaneIndex(0,1,room.Max.x);
  Require(room.TryOpeningFace(openingCase,true,out openingAxis,out openingSign)&&openingAxis==0&&openingSign==1,"Door at the floor boundary must belong to its room");
  openingCase.anchor.y=room.Max.y;
  Require(!room.TryOpeningFace(openingCase,true,out _,out _),"Opening at the next room's floor must not move with the lower room");
  var itemData=new ResortEditor.Item{kind=4,uid="path",position=new Vector3(2,3,4),rotation=37,scale=.8f,anchorsFromEnd=true,anchorPhase=.35f};
  itemData.bezierKeys=BezierBoardwalk.Default();itemData.bezierKeys[0].uid="node";
  itemData.bezierKeys[0].binding=new BezierAnchorBinding{active=true,type="edge",target="parent",edgeSlotSet=true,edgeSlot=5,side=-1,keyId="target-node",label="target"};
  itemData.planarScale=new Vector2(1.7f,.6f);
  var building=new BuildingData{baseStorey=1,baseFloorOffset=new Vector3(1,2,3),roofLayerOffset=Vector3.up};
  building.storeys.Add(new Storey{id=1,height=.26f});building.openings.Add(new WindowOpening{door=true,defaultEntranceDoor=true,anchored=true,width=1.3f,height=2.4f,anchor=Vector3.one});
  building.structures.Add(new StoreyStructure{storey=1,outdoor=true,scaleX=1.8f,scaleZ=.7f,offset=new Vector3(3,2,-1)});
  building.roomBlocks.Add(new RoomBlock{uid="initial-room",storey=1,origin=new Vector3(0,.26f,0)});building.roomBlocks.Add(new RoomBlock{uid="added-room",storey=1,origin=new Vector3(3,.26f,0)});
  building.roomPlanLoosePoints.Add(new RoomPlanLoosePoint{storey=1,position=new Vector2(2,3)});
  var floor=new ResortEditor.Group{id="floor",name=global::Seaside.LocalizedText.Get("ad9a748bf086392a"),role="storey",storey=1};floor.items.Add(itemData);
  var house=new ResortEditor.Group{id="house",name=global::Seaside.LocalizedText.Get("f0129ab31fcffec4"),isBuilding=true,typeId=0,presentation=new ResortEditor.Item{kind=0,generatedHouse=true},building=building};house.groups.Add(floor);
  var region=new ResortEditor.Group{id="region",name=global::Seaside.LocalizedText.Get("cb73c5808db80c35"),role="region"};region.groups.Add(house);
  var layout=new ResortEditor.Layout{hotbar=new List<int>{-1,6,7,11,12,3,14,19,29},hotbarSlot=4};layout.root.groups.Add(region);
  string json=JsonUtility.ToJson(layout);var restored=JsonUtility.FromJson<ResortEditor.Layout>(json);
  Require(JsonUtility.ToJson(restored)==json,"Layout round-trip changed serialized values");
  ResortEditor.ReadGroupDocument(restored);var restoredHouse=restored.items.Find(item=>item.uid=="house");var restoredItem=restored.items.Find(item=>item.uid=="path");
  Require(restoredHouse!=null&&ResortEditor.IsBuilding(restoredHouse)&&ReferenceEquals(restoredHouse.Building.roomBlocks,restoredHouse.blocks),"Building group or shared building data was lost");
  Require(restoredItem!=null&&restoredItem.owner=="house"&&restoredItem.storey==1&&restoredItem.bezierKeys[0].binding.active&&restoredItem.bezierKeys[0].binding.edgeSlot==5,"Group ownership or anchor binding was lost");
  Require(restoredHouse.windows[0].door&&restoredHouse.windows[0].defaultEntranceDoor&&restored.hotbar[0]==-1,"Door or empty hand was lost");
  Require(restoredItem.planarScale==itemData.planarScale&&restoredHouse.structures.Count==1&&restoredHouse.structures[0].scaleZ==.7f&&restoredHouse.structures[0].offset==new Vector3(3,2,-1),"Independent scale or storey structure transforms were lost");
  Require(restoredHouse.blocks.Count==2&&restoredHouse.blocks[0].uid=="initial-room"&&restoredHouse.blocks[1].uid=="added-room"&&restoredHouse.roomPlanLoosePoints.Count==1,"Room blocks or room-plan points were lost");
  var customLayout=new ResortEditor.Layout();var customRegion=new ResortEditor.Group{id="custom-region",role="region"};customRegion.groups.Add(new ResortEditor.Group{id="custom-house",isBuilding=true,typeId=8,building=new BuildingData()});customLayout.root.groups.Add(customRegion);
  ResortEditor.ReadGroupDocument(customLayout);var customHouse=customLayout.items.Find(item=>item.uid=="custom-house");Require(customHouse!=null&&customHouse.kind==8&&ResortEditor.IsBuilding(customHouse),"Building identity must come from the group, not the visual item ID");
  var rotated=new RoomBlock{origin=Vector3.zero,size=new Vector3(4,3,4),rotation=45};Require(rotated.ContainsFootprint(Vector3.zero)&&!rotated.ContainsFootprint(new Vector3(2.5f,0,2.5f)),"Rotated room footprint must not use its axis-aligned bounding box");
  var stackedRooms=ResortRoomDefaults.Blocks();stackedRooms.Add(new RoomBlock{origin=new Vector3(1,3.56f,0),size=new Vector3(4,3.3f,4)});
  Require(ResortBuilding.RoomFloorAt(stackedRooms,new Vector3(1,3.56f,0)),"Stacked room must retain its bottom floor");
  Require(!ResortBuilding.RoomFloorAt(stackedRooms,new Vector3(-2.5f,3.56f,0))&&!ResortBuilding.RoomFloorAt(stackedRooms,new Vector3(1,2,0)),"Built-in floor must stay within the room footprint and its base height");
  var handleBounds=new Bounds(new Vector3(7,2,-3),new Vector3(4,0,6));
  var resizeHouse=Matrix4x4.TRS(new Vector3(12,3,-8),Quaternion.Euler(0,37,0),new Vector3(1.2f,1,1.2f));
  foreach(int kind in new[]{5,2}){
   var furnishing=new ResortEditor.Item{kind=kind,position=resizeHouse.MultiplyPoint3x4(new Vector3(2,1,4)),rotation=73,scale=.8f,planarScale=new Vector2(1.1f,.9f),bezierKeys=BezierWaterSlide.Default()};
   var curve=JsonUtility.ToJson(new ResortEditor.Item{bezierKeys=furnishing.bezierKeys});
   GroupResizeRules.Apply(furnishing,resizeHouse,Vector3.zero,new Vector2(2,.5f),false);
   Require((furnishing.position-resizeHouse.MultiplyPoint3x4(new Vector3(4,1,2))).sqrMagnitude<.00001f,"Group resize must relocate furnishings in the rotated house frame");
   Require(furnishing.scale==.8f&&furnishing.planarScale==new Vector2(1.1f,.9f)&&furnishing.rotation==73,"Group resize changed furniture/slide size or rotation");
   Require(curve==JsonUtility.ToJson(new ResortEditor.Item{bezierKeys=furnishing.bezierKeys}),"Group resize reshaped the slide curve");
  }
  var hardFloor=new ResortEditor.Item{kind=14,position=Vector3.one,planarScale=Vector2.one};GroupResizeRules.Apply(hardFloor,Matrix4x4.identity,Vector3.zero,new Vector2(2,.5f),true);
  Require(hardFloor.planarScale==new Vector2(2,.5f),"Hard finishes did not resize");
  for(int corner=0;corner<4;corner++){
   var opposite=new Vector3((corner&1)==0?handleBounds.max.x:handleBounds.min.x,2,(corner&2)==0?handleBounds.max.z:handleBounds.min.z);
   var desired=opposite+new Vector3((corner&1)==0?-9:9,100,(corner&2)==0?-5:5);
   var resized=PositionHandleMath.Resize(handleBounds,corner,desired);
   var actualOpposite=new Vector3((corner&1)==0?resized.max.x:resized.min.x,resized.center.y,(corner&2)==0?resized.max.z:resized.min.z);
   Require((actualOpposite-opposite).sqrMagnitude<.00001f&&Mathf.Abs(resized.size.x-9)<.00001f&&Mathf.Abs(resized.size.z-5)<.00001f,"Corner resize must keep its opposite corner fixed");
   var crossed=PositionHandleMath.Resize(handleBounds,corner,opposite-(desired-opposite));
   Require(crossed.size.x>=.0999f&&crossed.size.z>=.0999f&&crossed.center.y==2,"Corner crossing must not invert scale or change height");
  }
  return new{sections=ResortItemCatalog.SectionNames.Length,visibleItems=coverage.Count,uniqueCoverage=true,replacementCompatibility=true,layoutRoundTrip=true,anchorBindingPersistence=true,buildingGroup=true,sceneUntouched=true};
 }
}
}
