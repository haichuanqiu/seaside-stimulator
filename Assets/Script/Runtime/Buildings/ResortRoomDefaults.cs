using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class ResortRoomDefaults {
 public static List<RoomBlock> Blocks(){var room=RoomBlock.Base();room.storey=1;return new List<RoomBlock>{room};}
 public static void BuildEnvelope(GameObject house,BuildingData data){
  var building=house.GetComponentInChildren<ResortBuilding>(true);if(!building)building=house.AddComponent<ResortBuilding>();
  building.Initialize(data);
 }
 public static WindowOpening FrontDoor(RoomBlock room)=>new WindowOpening{
  door=true,defaultEntranceDoor=true,anchored=true,width=ItemSystem.Get(29).OpeningWidth,height=ItemSystem.Get(29).OpeningHeight,
  wall=BuildingGeometry.PlaneIndex(2,-1,room.Min.z),
  anchor=new Vector3(room.origin.x,room.origin.y+ItemSystem.Get(29).OpeningHeight/2,room.Min.z)
 };
}
public partial class ResortEditor {
 ResortBuilding HouseBuilding(Placed house,bool create=false){
  if(house==null||!house.go)return null;
  var building=house.go.GetComponentInChildren<ResortBuilding>(true);
  if(building||!create)return building;
  return house.go.AddComponent<ResortBuilding>();
 }
 void RebuildHouseEnvelope(Placed house){
  if(house.data.blocks.Count>0||house.data.interiorWalls.Count>0)ResortRoomDefaults.BuildEnvelope(house.go,house.data.Building);
  else {var building=HouseBuilding(house);if(building)building.ClearGeneratedSurfaces();RebuildWindows(house);}
 }
}
}
