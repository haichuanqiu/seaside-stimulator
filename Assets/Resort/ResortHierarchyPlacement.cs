using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool hierarchyReposition,hierarchyRepositionRecorded;Vector3 hierarchyRepositionTotal;string hierarchyRepositionOwner;
 int hierarchyRepositionLayer;SelectionDepth hierarchyRepositionDepth;bool hierarchyRepositionOutdoor;Plane hierarchyRepositionPlane;
 void BeginHierarchyReposition(){
  EndPositionEdit();
  var house=CurrentHouse();if(house==null)return;
  if(selectedFloor&&selectedFloor.name=="Deck"&&house.data.kind==0)SelectArea(true,true);
  if(bezierDragging)StopBezierGizmoDrag();
  hierarchyReposition=true;hierarchyRepositionRecorded=false;hierarchyRepositionTotal=Vector3.zero;hierarchyRepositionOwner=house.data.uid;
  hierarchyRepositionLayer=CurrentGroupLayer(house);hierarchyRepositionDepth=selectionDepth;hierarchyRepositionOutdoor=outdoorArea;
  var center=selectedBlock!=null?house.go.transform.TransformPoint(selectedBlock.origin):StructureScope?StructurePosition(house,hierarchyRepositionLayer):GroupPosition(house,hierarchyRepositionLayer);
  hierarchyRepositionPlane=new Plane(Vector3.up,center);placementClick=false;message="移动鼠标调整整组位置 · 右键单击放下 · Esc 撤回本次移动";
 }
 void EndHierarchyReposition(bool cancel=false){
  if(!hierarchyReposition)return;
  var house=FindItem(hierarchyRepositionOwner);
  if(cancel&&house!=null&&selectionDepth==hierarchyRepositionDepth)MoveHierarchyGroup(house,hierarchyRepositionLayer,-hierarchyRepositionTotal);
  hierarchyReposition=false;placementClick=false;message=cancel?"已撤回本次整组移动":"已放下整组，可调整参数";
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
 void DrawHierarchyRepositionButton(Rect rect){float width=(rect.width-6)/2;if(GUI.Button(new Rect(rect.x,rect.y,width,rect.height),hierarchyReposition?"放下整组":"重新拖动",button)){if(hierarchyReposition)EndHierarchyReposition();else BeginHierarchyReposition();}DrawPositionEditButton(new Rect(rect.x+width+6,rect.y,width,rect.height));}
}
}
