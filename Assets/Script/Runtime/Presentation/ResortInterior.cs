using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 GameObject room;
 bool cameraReady;
 Vector3 cameraLook;
 float outsideHeight;
 void EnterRoom(GameObject house){
  houseExteriorView=false;
  if(!house)return;var owner=objects.Find(p=>p.go&&(p.go==house||house.transform.IsChildOf(p.go.transform)));
  if(owner!=null&&!IsContainer(owner.data)){var ancestor=ContainerAncestor(PlacedNode(owner.data.uid));owner=ancestor==null?null:FindItem(ancestor.placedUid);}
  if(owner==null||!IsContainer(owner.data))return;house=owner.go;
  if(room==null)outsideHeight=height;
  Cancel();selectionDepth=SelectionDepth.House;browseCatalog=false;room=house;floorPreview=false;activeLevel=0;interior=true;category=(int)CatalogSection.Furniture;
  target=house.transform.TransformPoint(new Vector3(0,.9f,0));
  yaw=house.transform.eulerAngles.y+28;pitch=48;
  var building=house.GetComponentInChildren<ResortBuilding>(true);distance=(building?Mathf.Max(15,building.LocalBounds.size.magnitude*1.5f):15)*house.transform.localScale.x;
  var container=CurrentHouse();if(container!=null&&container.data.kind==BoardwalkGroupKind){var bounds=ContainerBounds(container);target=bounds.center;distance=Mathf.Max(20,bounds.size.magnitude*1.5f);}
  height=FurnitureHeight;BindSpecialEditorContext(CurrentHouse());
  message=global::Seaside.LocalizedText.Get("25290a9ea1cbb44f");
  RefreshCutaway();RefreshFloorVisuals();
 }
 void ExitRoom(){LeaveSpecialEditor();}
 void CloseSpecialEditor(){
  holdWallsAfterOpening=false;
  houseExteriorView=false;
  ownershipNodeId=null;
  hierarchyLegacy=false;
  Cancel();selectionDepth=SelectionDepth.World;browseCatalog=false;room=null;floorPreview=false;activeLevel=0;interior=false;selected=null;category=(int)CatalogSection.Structure;height=outsideHeight;
  ResetIslandView();
  foreach(var o in objects)if(o.go)ApplyCutaway(o.go);
  message=global::Seaside.LocalizedText.Get("2376ad761b7e6aa3");
 }
 void AnimateCamera(){
  var desired=target+Quaternion.Euler(pitch,yaw,0)*new Vector3(0,0,-distance);
  float blend=cameraReady&&Application.isPlaying?1-Mathf.Exp(-Time.unscaledDeltaTime*7):1;
  cam.transform.position=Vector3.Lerp(cam.transform.position,desired,blend);
  cameraLook=Vector3.Lerp(cameraReady?cameraLook:target,target,blend);
  cam.transform.LookAt(cameraLook);cameraReady=true;
 }
 void RefreshCutaway(){foreach(var o in objects)if(IsBuilding(o.data))ApplyCutaway(o.go);}
 void ApplyCutaway(GameObject house){
  bool cut=interior&&floorPreview&&selectionDepth!=SelectionDepth.House&&house==room;bool showWalls=tool==12||holdWallsAfterOpening||selectedWindow||(selected!=null&&selected.data.kind==44);var details=house.GetComponentInChildren<PalaceDetails>(true);if(details)details.SetInterior(cut,cut?RoomFloor:0);var building=house.GetComponentInChildren<ResortBuilding>(true);if(building){building.SetCutaway(cut,activeLevel,cam,showWalls,cut?RoomFloor:float.NaN,cut&&floorPreview);return;}
 }
}
}



