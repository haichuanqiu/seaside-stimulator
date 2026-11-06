using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool rightPointerHeld,rightPointerDragged;Vector2 rightPointerStart;
 void HandlePointerEvent(EventType type,int button,Vector2 position,Vector2 delta){
  bool over=OverUI(position); if(HandleYachtPointer(type,button,position)){placementClick=false;if(Event.current!=null)Event.current.Use();return;}
  if(HandlePositionHandles(type,button,position)){placementClick=false;if(Event.current!=null)Event.current.Use();return;}
  if(hierarchyReposition&&!over){if(type==EventType.MouseUp&&button==1)EndHierarchyReposition();if(type==EventType.MouseDown||type==EventType.MouseDrag||type==EventType.MouseUp){if(Event.current!=null)Event.current.Use();return;}}
  if(HandleBezierGizmoPointer(type,button,position)){placementClick=false;if(Event.current!=null)Event.current.Use();return;}
  if(tool==4&&button==0){if(type==EventType.MouseDown&&!over)boardwalkDown=true;if(type==EventType.MouseUp)boardwalkUp=true;return;}
  if(type==EventType.MouseDown&&button==0&&!over&&(!preview||CrossFloorStairTool))placementClick=true;
  if(type==EventType.MouseDown&&button==1){rightPointerHeld=!over;rightPointerDragged=false;rightPointerStart=position;}
  if(type==EventType.MouseDrag&&button==1&&rightPointerHeld){
   if((position-rightPointerStart).sqrMagnitude>16)rightPointerDragged=true;
   if(rightPointerDragged&&!over)pendingOrbit+=delta;
  }
  if(type==EventType.MouseUp&&button==1){
   bool dragged=rightPointerDragged||(position-rightPointerStart).sqrMagnitude>16;
   if(rightPointerHeld&&!dragged&&!over&&preview&&!CrossFloorStairTool)placementClick=true;
   rightPointerHeld=false;rightPointerDragged=false;
  }
 }
}
}
