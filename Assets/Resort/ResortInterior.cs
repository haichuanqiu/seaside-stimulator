using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 GameObject room;
 bool cameraReady;
 Vector3 cameraLook;
 float outsideHeight=1.1f;
 void EnterRoom(GameObject house){
  if(room==null)outsideHeight=height;
  Cancel();selectionDepth=SelectionDepth.House;browseCatalog=false;room=house;floorPreview=false;activeLevel=0;interior=true;category=(int)CatalogSection.Furniture;
  target=house.transform.TransformPoint(new Vector3(0,.9f,0));
  yaw=house.transform.eulerAngles.y+28;pitch=48;
  var building=house.GetComponent<ResortBuilding>();distance=(building?Mathf.Max(15,building.LocalBounds.size.magnitude*1.5f):15)*house.transform.localScale.x;
  var container=CurrentHouse();if(container!=null&&container.data.kind==BoardwalkGroupKind){var bounds=ContainerBounds(container);target=bounds.center;distance=Mathf.Max(20,bounds.size.magnitude*1.5f);}
  height=FurnitureHeight;
  message="室内编辑：选择家具放到地板上 · 右键环绕 · Esc 或右下角返回";
  RefreshCutaway();RefreshFloorVisuals();
 }
 void ExitRoom(){
  Cancel();selectionDepth=SelectionDepth.World;browseCatalog=false;room=null;floorPreview=false;activeLevel=0;interior=false;selected=null;category=(int)CatalogSection.Structure;height=outsideHeight;
  target=new Vector3(0,0,5);distance=86;pitch=47;yaw=35;
  foreach(var o in objects)ApplyCutaway(o.go);
  message="全岛编辑：点击水屋进入室内";
 }
 void AnimateCamera(){
  var desired=target+Quaternion.Euler(pitch,yaw,0)*new Vector3(0,0,-distance);
  float blend=cameraReady&&Application.isPlaying?1-Mathf.Exp(-Time.unscaledDeltaTime*7):1;
  cam.transform.position=Vector3.Lerp(cam.transform.position,desired,blend);
  cameraLook=Vector3.Lerp(cameraReady?cameraLook:target,target,blend);
  cam.transform.LookAt(cameraLook);cameraReady=true;
 }
 void RefreshCutaway(){foreach(var o in objects)if(o.data.kind==0)ApplyCutaway(o.go);}
 void ApplyCutaway(GameObject house){
  bool cut=interior&&house==room;var details=house.GetComponentInChildren<PalaceDetails>(true);if(details)details.SetInterior(cut,cut?RoomFloor:0);var building=house.GetComponent<ResortBuilding>();if(building){building.SetCutaway(cut,activeLevel,cam,tool==12,cut?RoomFloor:float.NaN,cut&&floorPreview);return;}
  Vector3 localCamera=cam?house.transform.InverseTransformPoint(cam.transform.position):Vector3.zero;
  foreach(Transform part in house.transform){
   if(part.name=="Hidden wall footprint")continue;
   bool visible=true;
   if(part.name=="Roof"||part.name=="Ceiling")visible=!cut;
   else if(cut&&tool!=12){
    if(part.name=="Rear wall")visible=localCamera.z<=.3f;
    else if(part.name=="Side wall"||part.name=="Window")visible=part.localPosition.x*localCamera.x<=.3f;
    else if(part.name=="Front post")visible=localCamera.z>=-.3f;
   }
   if(part.gameObject.activeSelf!=visible)part.gameObject.SetActive(visible);
   var wall=part.GetComponent<ResortWall>();if(wall)wall.ShowFootprint(cut&&!visible);
  }
 }
}
}



