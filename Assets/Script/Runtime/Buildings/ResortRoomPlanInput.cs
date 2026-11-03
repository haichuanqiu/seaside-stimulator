using UnityEngine;
using UnityEngine.InputSystem;
namespace Seaside {
public partial class ResortEditor {
 int roomPlanDrag=-1,roomPlanDownPoint=-1,roomPlanDownEdge=-1;bool roomPlanDragged,roomPlanPanning,roomPlanPanMoved;float roomPlanTemplate;
 Vector2 roomPlanDown,roomPlanLastPointer,roomPlanPointer;
 Rect RoomPlanCanvas=>new Rect(278,100,Mathf.Max(100,Screen.width/UIScale-294),Mathf.Max(100,Screen.height/UIScale-158));
 Vector2 RoomPlanScreen(Vector2 p){var h=RoomPlanHouse;var v=cam.WorldToScreenPoint(h.go.transform.TransformPoint(new Vector3(p.x,roomPlanBase,p.y)));return new Vector2(v.x,Screen.height-v.y)/UIScale;}
 bool RoomPlanLocal(Vector2 gui,out Vector2 local){
  local=Vector2.zero;var h=RoomPlanHouse;if(h==null)return false;var plane=new Plane(Vector3.up,h.go.transform.TransformPoint(Vector3.up*roomPlanBase));var ray=cam.ScreenPointToRay(new Vector2(gui.x*UIScale,Screen.height-gui.y*UIScale));if(!plane.Raycast(ray,out float d))return false;var p=h.go.transform.InverseTransformPoint(ray.GetPoint(d));local=new Vector2(p.x,p.z);return true;
 }
 RoomBlock roomPlanGridBlock;
 Vector2 RoomPlanGridOrigin {
  get {
   if (roomPlanGridBlock == null) return Vector2.zero;
   var size = roomPlanGridBlock.size;
   var corner = roomPlanGridBlock.origin + roomPlanGridBlock.Orientation * new Vector3(-size.x / 2, 0, -size.z / 2);
   return new Vector2(corner.x, corner.z);
  }
 }
 Vector2 RoomPlanGridDirection(Vector2 point, bool inverse){
  if (roomPlanGridBlock == null) return point;
  var turn = roomPlanGridBlock.Orientation;
  if (inverse) turn = Quaternion.Inverse(turn);
  var rotated = turn * new Vector3(point.x, 0, point.y);
  return new Vector2(rotated.x, rotated.z);
 }
 Vector2 RoomPlanSnap(Vector2 p, bool snapToWall = true){
  var origin = RoomPlanGridOrigin;
  var offset = RoomPlanGridDirection(p - origin, true);
  var grid = snap ? origin + RoomPlanGridDirection(new Vector2(Mathf.Round(offset.x * 2) / 2, Mathf.Round(offset.y * 2) / 2), false) : p;
  if (!snapToWall) return grid;

  var pointer = RoomPlanScreen(p);
  var result = grid;
  float best = 14 * 14;
  foreach (var (a, b) in roomPlanShellWalls){
   var direction = b - a;
   float along = Mathf.Clamp01(Vector2.Dot(p - a, direction) / direction.sqrMagnitude);
   var nearest = a + along * direction;
   float distance = (RoomPlanScreen(nearest) - pointer).sqrMagnitude;
   if (distance >= best) continue;
   best = distance;
   along = Mathf.Clamp01(Vector2.Dot(grid - a, direction) / direction.sqrMagnitude);
   result = a + along * direction;
  }
  return result;
 }
 void FrameRoomPlan(){
  var h=RoomPlanHouse;if(h==null)return;var b=new Bounds(new Vector3(0,roomPlanBase,0),Vector3.zero);bool any=false;
  foreach(var r in h.data.blocks)if(r.storey==roomPlanStorey){if(!any){b=new Bounds(r.origin,Vector3.zero);any=true;}b.Encapsulate(r.Min);b.Encapsulate(r.Max);}
  foreach(var p in roomPlanVertices)if(!p.removed){var v=new Vector3(p.position.x,roomPlanBase,p.position.y);if(!any){b=new Bounds(v,Vector3.zero);any=true;}b.Encapsulate(v);}
  roomPlanCenter=new Vector2(b.center.x,b.center.z);var scale=h.go.transform.lossyScale;float aspect=RoomPlanCanvas.width/RoomPlanCanvas.height;roomPlanZoom=Mathf.Max(3,b.size.z*Mathf.Abs(scale.z)/2+2,(b.size.x*Mathf.Abs(scale.x)/2+2)/aspect);UpdateRoomPlanCamera();
 }
 void UpdateRoomPlanCamera(){
  var h=RoomPlanHouse;if(h==null)return;var canvas=RoomPlanCanvas;cam.rect=new Rect(0,0,1,1);cam.orthographic=true;cam.orthographicSize=roomPlanZoom*Screen.height/(canvas.height*UIScale);
  var world=h.go.transform.TransformPoint(new Vector3(roomPlanCenter.x,roomPlanBase,roomPlanCenter.y));var rotation=Quaternion.Euler(90,h.go.transform.eulerAngles.y,0);
  var offset=canvas.center*UIScale-new Vector2(Screen.width,Screen.height)/2;
  float metersPerPixel=2*cam.orthographicSize/Screen.height;
  world-=rotation*new Vector3(offset.x,-offset.y,0)*metersPerPixel;
  cam.transform.SetPositionAndRotation(world+Vector3.up*100,rotation);
 }
 int PickRoomPlanPoint(Vector2 gui){int found=-1;float best=12*12;for(int i=0;i<roomPlanVertices.Count;i++){if(roomPlanVertices[i].removed)continue;float d=(RoomPlanScreen(roomPlanVertices[i].position)-gui).sqrMagnitude;if(d<best){best=d;found=i;}}return found;}
 int PickRoomPlanEdge(Vector2 gui){int found=-1;float best=8*8;for(int i=0;i<roomPlanEdges.Count;i++){var e=roomPlanEdges[i];var a=RoomPlanScreen(roomPlanVertices[e.a].position);var b=RoomPlanScreen(roomPlanVertices[e.b].position);float t=Mathf.Clamp01(Vector2.Dot(gui-a,b-a)/Mathf.Max(.0001f,(b-a).sqrMagnitude));float d=(gui-Vector2.Lerp(a,b,t)).sqrMagnitude;if(d<best){best=d;found=i;}}return found;}
 void TickRoomPlan(){
  if(RoomPlanHouse==null){ExitRoomPlan();return;}UpdateRoomPlanCamera();var k=Keyboard.current;if(k==null)return;
  if(k.escapeKey.wasPressedThisFrame){if(roomPlanChain>=0||roomPlanTemplate>0){roomPlanChain=-1;roomPlanTemplate=0;}else ExitRoomPlan();return;}
  if(k.zKey.wasPressedThisFrame&&(k.ctrlKey.isPressed||k.leftMetaKey.isPressed)){UndoRoomPlan();return;}
  if(k.deleteKey.wasPressedThisFrame||k.backspaceKey.wasPressedThisFrame)DeleteRoomPlanSelection();
 }
 void HandleRoomPlanPointer(Event ev){
  var gui=ev.mousePosition/UIScale;roomPlanPointer=gui;bool inside=RoomPlanCanvas.Contains(gui);
  if(ev.type==EventType.ScrollWheel&&inside){roomPlanZoom=Mathf.Clamp(roomPlanZoom*Mathf.Exp(ev.delta.y*.07f),1,250);UpdateRoomPlanCamera();ev.Use();return;}
  if(ev.type==EventType.MouseDown&&ev.button==1&&inside){roomPlanPanning=true;roomPlanPanMoved=false;roomPlanDown=roomPlanLastPointer=gui;ev.Use();return;}
  if(ev.type==EventType.MouseDrag&&ev.button==1&&roomPlanPanning){if((gui-roomPlanDown).sqrMagnitude>9)roomPlanPanMoved=true;if(RoomPlanLocal(roomPlanLastPointer,out var a)&&RoomPlanLocal(gui,out var b))roomPlanCenter+=a-b;roomPlanLastPointer=gui;UpdateRoomPlanCamera();ev.Use();return;}
  if(ev.type==EventType.MouseUp&&ev.button==1&&roomPlanPanning){if(!roomPlanPanMoved)roomPlanChain=-1;roomPlanPanning=false;ev.Use();return;}
  if(roomPlanTemplate>0){if(ev.type==EventType.MouseDrag){ev.Use();return;}if(ev.type==EventType.MouseUp&&ev.button==0){if(inside&&RoomPlanLocal(gui,out var p))AddRoomPlanSquare(RoomPlanSnap(p, false),roomPlanTemplate);roomPlanTemplate=0;ev.Use();}return;}
  if(ev.type==EventType.MouseDown&&ev.button==0&&inside){roomPlanDown=gui;roomPlanDownPoint=PickRoomPlanPoint(gui);roomPlanDownEdge=roomPlanDownPoint<0?PickRoomPlanEdge(gui):-1;roomPlanDrag=roomPlanDownPoint;roomPlanDragged=false;ev.Use();return;}
  if(ev.type==EventType.MouseDrag&&ev.button==0&&roomPlanDrag>=0){if((gui-roomPlanDown).sqrMagnitude>9&&!roomPlanDragged){RememberRoomPlan();roomPlanDragged=true;roomPlanSelected=roomPlanDrag;roomPlanLine=-1;roomPlanChain=-1;}if(roomPlanDragged&&inside&&RoomPlanLocal(gui,out var p))MoveRoomPlanPoint(roomPlanDrag,RoomPlanSnap(p));ev.Use();return;}
  if(ev.type==EventType.MouseUp&&ev.button==0&&roomPlanDownPoint>=-1){
   if(!roomPlanDragged&&inside&&(gui-roomPlanDown).sqrMagnitude<36&&RoomPlanLocal(gui,out var p)){
    if(roomPlanDraw){if(roomPlanDownPoint>=0)p=roomPlanVertices[roomPlanDownPoint].position;else if(roomPlanDownEdge<0)p=RoomPlanSnap(p);PlaceRoomPlanPoint(p,roomPlanDownPoint,roomPlanDownEdge);}
    else{roomPlanSelected=roomPlanDownPoint;roomPlanLine=roomPlanDownEdge;roomPlanChain=-1;}
   }
   roomPlanDrag=-1;roomPlanDownPoint=-2;roomPlanDownEdge=-1;if(inside||roomPlanDragged)ev.Use();roomPlanDragged=false;
  }
 }
}
}
