using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool hierarchyReposition,hierarchyRepositionRecorded;Vector3 hierarchyRepositionTotal;string hierarchyRepositionOwner;
 int hierarchyRepositionLayer;SelectionDepth hierarchyRepositionDepth;bool hierarchyRepositionOutdoor;Plane hierarchyRepositionPlane;
 void BeginHierarchyReposition(){
  EndPositionEdit();
  var house=CurrentHouse();if(house==null)return;
  if(SelectedExteriorDeck){BeginPositionEdit();return;}
  if(bezierDragging)StopBezierGizmoDrag();
  hierarchyReposition=true;hierarchyRepositionRecorded=false;hierarchyRepositionTotal=Vector3.zero;hierarchyRepositionOwner=house.data.uid;
  hierarchyRepositionLayer=CurrentGroupLayer(house);hierarchyRepositionDepth=selectionDepth;hierarchyRepositionOutdoor=outdoorArea;
  var center=selectedBlock!=null?house.go.transform.TransformPoint(selectedBlock.origin):StructureScope?StructurePosition(house,hierarchyRepositionLayer):GroupPosition(house,hierarchyRepositionLayer);
  hierarchyRepositionPlane=new Plane(Vector3.up,center);placementClick=false;message=global::Seaside.LocalizedText.Get("754fa59fc93428f5");
 }
 void EndHierarchyReposition(bool cancel=false){
  if(!hierarchyReposition)return;
  var house=FindItem(hierarchyRepositionOwner);
  if(cancel&&house!=null&&selectionDepth==hierarchyRepositionDepth)MoveHierarchyGroup(house,hierarchyRepositionLayer,-hierarchyRepositionTotal);
  hierarchyReposition=false;placementClick=false;message=cancel?global::Seaside.LocalizedText.Get("37e12e52bcc53e03"):global::Seaside.LocalizedText.Get("7b1a72e8e2017f00");
 }
 void TickHierarchyReposition(Vector2 pointer){
  var house=FindItem(hierarchyRepositionOwner);
  if(house==null||CurrentHouse()!=house||selectionDepth!=hierarchyRepositionDepth||StructureScope&&outdoorArea!=hierarchyRepositionOutdoor){EndHierarchyReposition();return;}
  if(OverUI(pointer)||!hierarchyRepositionPlane.Raycast(cam.ScreenPointToRay(pointer),out float distance))return;
  var center=selectedBlock!=null?house.go.transform.TransformPoint(selectedBlock.origin):StructureScope?StructurePosition(house,hierarchyRepositionLayer):GroupPosition(house,hierarchyRepositionLayer);
  var delta=cam.ScreenPointToRay(pointer).GetPoint(distance)-center;delta.y=0;
  if(delta.sqrMagnitude<.0000001f)return;
  if(!hierarchyRepositionRecorded){Remember();hierarchyRepositionRecorded=true;}
  MoveHierarchyGroup(house,hierarchyRepositionLayer,delta);hierarchyRepositionTotal+=delta;
 }
 void DrawHierarchyRepositionButton(Rect rect){float width=(rect.width-6)/2;if(GUI.Button(new Rect(rect.x,rect.y,width,rect.height),hierarchyReposition?global::Seaside.LocalizedText.Get("5476c7dd0854eaa4"):global::Seaside.LocalizedText.Get("b3fa06b3b464a867"),button)){if(hierarchyReposition)EndHierarchyReposition();else BeginHierarchyReposition();}DrawPositionEditButton(new Rect(rect.x+width+6,rect.y,width,rect.height));}
}
}
