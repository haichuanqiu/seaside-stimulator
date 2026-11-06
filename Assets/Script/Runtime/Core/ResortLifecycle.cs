using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void OnEnable(){
  title=null;small=null;button=null;

  selected=null;selectedFloor=null;selectedWindow=null;selectedBlock=null;housePlacementData=null;
  selectionDepth=room?SelectionDepth.Floor:SelectionDepth.World;
  if(!Application.isPlaying)return;
  RebindHierarchyPrimitives();
  foreach(var placed in objects)if(placed.go){ItemSystem.Rebind(placed.go,placed.data);}
  // Unity hot reload can split inline object identities; rebind generated geometry to saved data.
  foreach(var placed in objects)if(placed.go&&IsBuilding(placed.data)){
   RebuildHouseEnvelope(placed);
   InitializeFloors(placed);
  }
  foreach(var item in objects){BindWaterProp(item);BindPoolSpace(item);BindNegativeTriggers(item);}
  foreach(var placed in objects)if(placed.go&&placed.data.kind==2){EnsureSlideCurve(placed.data);RebuildBezier(placed);}
 }
 void OnDisable(){
  if(presetWorkshop&&cam)ClosePresetWorkshop();
  StopYachtDrag();
  EndPositionEdit();EndHierarchyReposition();
  if(bezierDragging)StopBezierGizmoDrag();
  ClearSliderAnchorCapture();
  if(!walkMode)return;
  if(cam&&walkReturn!=null)ExitWalk();
  else{walkMode=false;StopWalkResources();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
 }
 void OnDestroy(){
  if(presetRoot)Destroy(presetRoot);
  ClearHierarchyPrimitives();
  if(selectionFrame)Destroy(selectionFrame);
  if(bezierDotTexture)Destroy(bezierDotTexture);
 }
}
}
