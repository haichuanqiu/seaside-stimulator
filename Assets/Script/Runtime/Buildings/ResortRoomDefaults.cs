using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class ResortRoomDefaults {
 public static List<RoomBlock> Blocks(){var room=RoomBlock.Base();room.storey=1;return new List<RoomBlock>{room};}
 public static WindowOpening FrontDoor(RoomBlock room)=>new WindowOpening{
  door=true,defaultEntranceDoor=true,anchored=true,width=ResortItemCatalog.Get(29).OpeningWidth,height=ResortItemCatalog.Get(29).OpeningHeight,
  wall=ResortBuilding.PlaneIndex(2,-1,room.Min.z),
  anchor=new Vector3(room.origin.x,room.origin.y+ResortItemCatalog.Get(29).OpeningHeight/2,room.Min.z)
 };
}
public partial class ResortEditor {
 ResortBuilding HouseBuilding(Placed house,bool create=false){
  if(house==null||!house.go)return null;
  var building=house.go.GetComponentInChildren<ResortBuilding>(true);
  if(building||!create)return building;
  return house.go.AddComponent<ResortBuilding>();
 }
 static bool PrepareClosedHouse(Item data){
  if(data.kind!=0||data.allowEmptyBuilding||data.preset==LagoonPalace.Key||data.blocks.Count>0)return false;
  var room=DefaultRoomBlock(data);if(room.storey==0)room.storey=data.storeys.Count>0?data.storeys[0].id:1;
  // Old three-wall houses stored window coordinates relative to their individual walls.
  foreach(var opening in data.windows)if(!opening.anchored&&opening.wall>=0&&opening.wall<=2){
   int oldWall=opening.wall;var anchor=oldWall==0?new Vector3(opening.x,1.8f+opening.y,2.6f):oldWall==1?new Vector3(-3,1.8f+opening.y,opening.x):new Vector3(3,1.8f+opening.y,-opening.x);
   opening.anchor=anchor+data.baseFloorOffset;opening.anchored=true;int axis=oldWall==0?2:0,sign=oldWall==1?-1:1;
   opening.wall=ResortBuilding.PlaneIndex(axis,sign,opening.anchor[axis]);
  }
  data.blocks.Add(room);
  bool frontDoor=false;foreach(var opening in data.windows)if(opening.door&&opening.wall==ResortBuilding.PlaneIndex(2,-1,room.Min.z))frontDoor=true;
  if(!frontDoor)data.windows.Add(ResortRoomDefaults.FrontDoor(room));
  return true;
 }
 void RebuildHouseEnvelope(Placed house){
  PrepareClosedHouse(house.data);
  if(house.data.blocks.Count>0)HouseBuilding(house,true).Initialize(house.data.blocks,house.data.windows,house.data.interiorWalls);
  else {var building=HouseBuilding(house);if(building)building.ClearGeneratedSurfaces();RebuildWindows(house);}
 }
 void AlignDefaultHouseDoor(Placed house){
  if(house.data.preset==LagoonPalace.Key||house.data.blocks.Count==0)return;
  Placed entry=null;foreach(var p in objects)if(p.data.kind==31&&p.data.owner==house.data.uid){entry=p;break;}if(entry==null)return;
  var block=house.data.blocks[0];var expected=ResortRoomDefaults.FrontDoor(block);
  var door=house.data.windows.Find(o=>o.defaultEntranceDoor);
  // Recognise the generated door from layouts made before it carried an explicit tag.
  if(door==null)door=house.data.windows.Find(o=>o.door&&o.anchored&&o.wall==expected.wall&&(o.anchor-expected.anchor).sqrMagnitude<.00001f&&Mathf.Abs(o.width-1.3f)<.001f&&Mathf.Abs(o.height-2.4f)<.001f);
  if(door==null)return;
  var local=house.go.transform.InverseTransformPoint(entry.go.transform.position)-block.origin;
  int axis=Mathf.Abs(local.x)/(block.size.x/2)>Mathf.Abs(local.z)/(block.size.z/2)?0:2;
  int sign=local[axis]>=0?1:-1;var anchor=block.origin+Vector3.up*(door.height/2);anchor[axis]=sign>0?block.Max[axis]:block.Min[axis];
  int along=axis==0?2:0;anchor[along]=Mathf.Clamp(block.origin[along]+local[along],block.Min[along]+door.width/2+.16f,block.Max[along]-door.width/2-.16f);
  int wall=ResortBuilding.PlaneIndex(axis,sign,anchor[axis]);door.defaultEntranceDoor=true;
  if(door.wall==wall&&(door.anchor-anchor).sqrMagnitude<.000001f)return;
  door.wall=wall;door.anchor=anchor;RebuildHouseEnvelope(house);InitializeFloors(house);
 }
}
}
