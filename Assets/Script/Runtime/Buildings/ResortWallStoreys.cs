using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void InitializeWallStoreys(Placed house){
  foreach(var wall in house.go.GetComponentsInChildren<ResortWall>(true)){
   if(!wall.gameObject.activeSelf&&wall.GetComponent<BuildingSurface>()==null)continue;
   var tag=wall.GetComponent<FloorMembership>();if(!tag)tag=wall.gameObject.AddComponent<FloorMembership>();
   tag.owner=house.data.uid;tag.item=house.data.uid;tag.wall=true;tag.roof=false;
   tag.localHeight=wall.transform.localPosition.y-wall.height/2;
   tag.key="wall:"+wall.index+":"+wall.transform.localPosition.ToString("F3")+":"+wall.width.ToString("F3")+":"+wall.height.ToString("F3");
   tag.storey=ClosestStorey(house,tag.localHeight+.01f);
   foreach(var block in house.data.blocks)if(Mathf.Abs(block.origin.y-tag.localHeight)<.03f){tag.storey=block.storey;break;}
   var partition=wall.GetComponent<InteriorWallIdentity>();if(partition){var data=house.data.interiorWalls.Find(w=>w.uid==partition.uid);if(data!=null){tag.key="partition:"+data.uid;tag.storey=data.storey;}}
   foreach(var change in house.data.floorOverrides)if(change.key==tag.key){tag.storey=change.storey;if(change.removed)wall.gameObject.SetActive(false);break;}
  }
 }
 bool DeleteGeneratedWall(){
  var house=CurrentHouse();if(house==null||!selectedFloor||!selectedFloor.wall||selectedFloor.GetComponent<InteriorWallIdentity>())return false;
  Remember();var change=house.data.floorOverrides.Find(value=>value.key==selectedFloor.key);
  if(change==null){change=new FloorOverride{key=selectedFloor.key,storey=selectedFloor.storey};house.data.floorOverrides.Add(change);}change.removed=true;
  selectedFloor.gameObject.SetActive(false);selectedFloor=null;RefreshFloorVisuals();message="已删除选中墙体 · Ctrl+Z 可撤销";return true;
 }
}
}
