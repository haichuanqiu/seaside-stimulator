using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void InitializeWallStoreys(Placed house){
  foreach(var wall in house.go.GetComponentsInChildren<ResortWall>(true)){
   var surface=wall.GetComponent<BuildingSurface>();if(surface&&surface.retired)continue;if(!wall.gameObject.activeSelf&&!surface)continue;
   var tag=wall.GetComponent<FloorMembership>();if(!tag)tag=wall.gameObject.AddComponent<FloorMembership>();
   tag.owner=house.data.uid;tag.item=house.data.uid;tag.wall=true;tag.roof=false;
   tag.localHeight=wall.transform.localPosition.y-wall.height/2;
   var p=wall.transform.localPosition;tag.key=System.FormattableString.Invariant($"wall:{wall.index}:{Mathf.RoundToInt(p.x*1000)}:{Mathf.RoundToInt(p.y*1000)}:{Mathf.RoundToInt(p.z*1000)}:{Mathf.RoundToInt(wall.width*1000)}:{Mathf.RoundToInt(wall.height*1000)}");
   tag.storey=ClosestStorey(house,tag.localHeight+.01f);
   foreach(var block in house.data.blocks)if(Mathf.Abs(block.origin.y-tag.localHeight)<.03f){tag.storey=block.storey;break;}
   var partition=wall.GetComponent<InteriorWallIdentity>();if(partition){var data=house.data.interiorWalls.Find(w=>w.uid==partition.uid);if(data!=null){tag.key="partition:"+data.uid;tag.storey=data.storey;}}
   if(surface)surface.removed=false;
   foreach(var change in house.data.floorOverrides)if(change.key==tag.key){tag.storey=change.storey;if(surface)surface.removed=change.removed;if(change.removed)wall.gameObject.SetActive(false);break;}
  }
 }
 bool DeleteGeneratedWall(){
  var house=CurrentHouse();if(house==null||!selectedFloor||!selectedFloor.wall||selectedFloor.GetComponent<InteriorWallIdentity>())return false;
  Remember();var change=house.data.floorOverrides.Find(value=>value.key==selectedFloor.key);
  if(change==null){change=new FloorOverride{key=selectedFloor.key,storey=selectedFloor.storey};house.data.floorOverrides.Add(change);}change.removed=true;
  var surface=selectedFloor.GetComponent<BuildingSurface>();if(surface){surface.removed=true;if(surface.wall)surface.wall.ShowFootprint(false);}
  selectedFloor.gameObject.SetActive(false);selectedFloor=null;var building=HouseBuilding(house);if(building)building.RemoveUnhostedOpenings();RefreshFloorVisuals();message=global::Seaside.LocalizedText.Get("3bccca63baf78604");return true;
 }
}
}
