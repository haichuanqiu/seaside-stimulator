using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
// Only unconnected points need extra storage. Connected points are recovered from native wall ends,
// so AI imports and the existing wall inspector remain the source of truth for geometry.
public partial class ResortEditor {
 sealed class RoomPlanVertex {public Vector2 position;public bool removed;}
 sealed class RoomPlanEdge {public int a,b;public InteriorWallData wall;}
 [Serializable] sealed class RoomPlanData {
  public List<InteriorWallData> walls=new List<InteriorWallData>();
  public List<RoomPlanLoosePoint> loosePoints=new List<RoomPlanLoosePoint>();
 }
 readonly List<RoomPlanVertex> roomPlanVertices=new List<RoomPlanVertex>();
 readonly List<(Vector2 a, Vector2 b)> roomPlanShellWalls = new List<(Vector2, Vector2)>();
 readonly List<RoomPlanEdge> roomPlanEdges=new List<RoomPlanEdge>();
 readonly Stack<string> roomPlanHistory = new Stack<string>();
 bool roomPlanFrameVisible;
 bool roomPlanMode,roomPlanDraw=true,roomPlanDirty;string roomPlanHouse;int roomPlanStorey,roomPlanSelected=-1,roomPlanLine=-1,roomPlanChain=-1;
 float roomPlanBase,roomPlanWallHeight,roomPlanZoom;Vector2 roomPlanCenter;
 Vector3 roomPlanCameraPosition;Quaternion roomPlanCameraRotation;Rect roomPlanCameraRect;
 bool roomPlanOrthographic;float roomPlanOriginalSize;
 Placed RoomPlanHouse=>FindItem(roomPlanHouse);
 bool RoomPlanEntryAvailable {get{var h=CurrentHouse();if(h==null||!IsBuilding(h.data)||preview||walkMode||presetWorkshop)return false;var l=CurrentEditorLocation();return (l.scope==EditorScope.Storey||StructureScope)&&ActualLayers(h.data).Exists(f=>f.id==StructureLayer(h));}}
 void OpenRoomPlan(){
  if(!RoomPlanEntryAvailable){message=global::Seaside.LocalizedText.Get("1c53f5df18db157f");return;}
  var h=CurrentHouse();int floor=StructureLayer(h);Cancel();EnsureHouse(h);
  roomPlanHouse=h.data.uid;roomPlanStorey=floor;var floors=ActualLayers(h.data);int index=floors.FindIndex(f=>f.id==floor);roomPlanBase=floors[index].height;
  roomPlanWallHeight=index+1<floors.Count?floors[index+1].height-roomPlanBase:h.data.blocks.Where(b=>b.storey==floor).Select(b=>b.size.y).DefaultIfEmpty(3.3f).Max();roomPlanWallHeight=Mathf.Max(.2f,roomPlanWallHeight);
  roomPlanCameraPosition=cam.transform.position;roomPlanCameraRotation=cam.transform.rotation;roomPlanCameraRect=cam.rect;roomPlanOrthographic=cam.orthographic;roomPlanOriginalSize=cam.orthographicSize;
  roomPlanMode=true;roomPlanDraw=true;roomPlanDirty=false;roomPlanSelected=roomPlanLine=roomPlanChain=-1;roomPlanDrag=-1;roomPlanDownPoint=-2;roomPlanTemplate=0;roomPlanPanning=false;
  roomPlanHistory.Clear();
  roomPlanFrameVisible = selectionFrame && selectionFrame.activeSelf;
  if (selectionFrame) selectionFrame.SetActive(false);
  LoadRoomPlan();FrameRoomPlan();
  pendingOrbit=Vector2.zero;pendingZoom=0;message=global::Seaside.LocalizedText.Get("126c3f387ec227a7");
 }
 void ExitRoomPlan(){
  if(!roomPlanMode)return;roomPlanMode=false;roomPlanTemplate=0;roomPlanDrag=-1;roomPlanPanning=false;roomPlanChain=-1;
  cam.rect=roomPlanCameraRect;cam.orthographic=roomPlanOrthographic;cam.orthographicSize=roomPlanOriginalSize;cam.transform.SetPositionAndRotation(roomPlanCameraPosition,roomPlanCameraRotation);
  roomPlanVertices.Clear();roomPlanEdges.Clear();placementClick=false;pendingOrbit=Vector2.zero;pendingZoom=0;if (selectionFrame) selectionFrame.SetActive(roomPlanFrameVisible); message=global::Seaside.LocalizedText.Get("d4c22edf7d747c21");
 }
 int RoomPlanVertexAt(Vector2 p){return roomPlanVertices.FindIndex(v=>!v.removed&&(v.position-p).sqrMagnitude<.0001f);}
 int RoomPlanGetVertex(Vector2 p){int i=RoomPlanVertexAt(p);if(i>=0)return i;roomPlanVertices.Add(new RoomPlanVertex{position=p});return roomPlanVertices.Count-1;}
 void LoadRoomPlan(){
  roomPlanVertices.Clear();roomPlanEdges.Clear();var h=RoomPlanHouse;if(h==null)return;
  roomPlanShellWalls.Clear();
  // The envelope builder has already removed the walls between connected blocks.
  foreach (var wall in h.go.GetComponentsInChildren<ResortWall>(true)){
   var membership = wall.GetComponent<FloorMembership>();
   if (!membership || membership.storey != roomPlanStorey || wall.GetComponent<InteriorWallIdentity>()) continue;
   var half = Vector3.right * (wall.width / 2);
   var start = h.go.transform.InverseTransformPoint(wall.transform.TransformPoint(-half));
   var end = h.go.transform.InverseTransformPoint(wall.transform.TransformPoint(half));
   var a = new Vector2(start.x, start.z);
   var b = new Vector2(end.x, end.z);
   if ((b - a).sqrMagnitude > .000001f) roomPlanShellWalls.Add((a, b));
  }
  LoadRoomPlanGeometry(CopyRoomPlan(new RoomPlanData{walls=h.data.interiorWalls,loosePoints=h.data.roomPlanLoosePoints??new List<RoomPlanLoosePoint>()}));
 }
 static RoomPlanData CopyRoomPlan(RoomPlanData data)=>JsonUtility.FromJson<RoomPlanData>(JsonUtility.ToJson(data));
 void LoadRoomPlanGeometry(RoomPlanData data){
  roomPlanVertices.Clear();roomPlanEdges.Clear();
  foreach(var w in data.walls.Where(w=>w.storey==roomPlanStorey)){var d=Quaternion.Euler(0,w.rotation,0)*Vector3.right*w.width/2;var a=w.position-d;var b=w.position+d;roomPlanEdges.Add(new RoomPlanEdge{a=RoomPlanGetVertex(new Vector2(a.x,a.z)),b=RoomPlanGetVertex(new Vector2(b.x,b.z)),wall=w});}
  foreach(var p in data.loosePoints??new List<RoomPlanLoosePoint>())if(p.storey==roomPlanStorey)RoomPlanGetVertex(p.position);
 }
 RoomPlanData RoomPlanDraft(){
  var draft = new RoomPlanData { walls = roomPlanEdges.Select(edge => edge.wall).ToList() };
  for (int i = 0; i < roomPlanVertices.Count; i++){
   if (!roomPlanVertices[i].removed && !roomPlanEdges.Any(edge => edge.a == i || edge.b == i))
    draft.loosePoints.Add(new RoomPlanLoosePoint { storey = roomPlanStorey, position = roomPlanVertices[i].position });
  }
  return draft;
 }
 void RememberRoomPlan(){
  roomPlanHistory.Push(JsonUtility.ToJson(RoomPlanDraft()));
 }
 void FlushRoomPlan(){
  var house = RoomPlanHouse;
  if (!roomPlanDirty || house == null) return;
  Remember();
  var draft = CopyRoomPlan(RoomPlanDraft());
  house.data.interiorWalls.RemoveAll(wall => wall.storey == roomPlanStorey);
  house.data.interiorWalls.AddRange(draft.walls);
  house.data.roomPlanLoosePoints ??= new List<RoomPlanLoosePoint>();
  house.data.roomPlanLoosePoints.RemoveAll(point => point.storey == roomPlanStorey);
  house.data.roomPlanLoosePoints.AddRange(draft.loosePoints);
  RebuildHouseEnvelope(house);
  InitializeFloors(house);
  RefreshCutaway();
  RefreshFloorVisuals();
  NegativeSpaceSystem.Refresh();
  roomPlanDirty = false;
  roomPlanHistory.Clear();
 }
 bool RoomPlanCanConnect(int a,int b)=>a>=0&&b>=0&&a!=b&&!roomPlanEdges.Any(e=>e.a==a&&e.b==b||e.a==b&&e.b==a)&&Vector2.Distance(roomPlanVertices[a].position,roomPlanVertices[b].position)>=.2f;
 void RoomPlanConnect(int a,int b){
  if(!RoomPlanCanConnect(a,b))return;var w=new InteriorWallData{uid=Guid.NewGuid().ToString("N"),name=global::Seaside.LocalizedText.Get("15e85b59e6279cfb"),storey=roomPlanStorey,height=roomPlanWallHeight,position=Vector3.up*roomPlanBase};var edge=new RoomPlanEdge{a=a,b=b,wall=w};roomPlanEdges.Add(edge);UpdateRoomPlanWall(edge);roomPlanDirty=true;
 }
 void UpdateRoomPlanWall(RoomPlanEdge e){
  var a=roomPlanVertices[e.a].position;var b=roomPlanVertices[e.b].position;var w=e.wall;float old=w.width;var middle=(a+b)/2;w.position=new Vector3(middle.x,w.position.y,middle.y);w.width=Vector2.Distance(a,b);w.rotation=Mathf.Atan2(-(b.y-a.y),b.x-a.x)*Mathf.Rad2Deg;
  foreach(var o in w.openings){o.x*=w.width/Mathf.Max(.001f,old);o.x=Mathf.Clamp(o.x,-w.width/2+o.width/2+.16f,w.width/2-o.width/2-.16f);}
 }
 bool MoveRoomPlanPoint(int index,Vector2 p){
  if(index<0||index>=roomPlanVertices.Count||roomPlanVertices[index].removed)return false;
  foreach(var e in roomPlanEdges.Where(e=>e.a==index||e.b==index)){float minimum=Mathf.Max(.2f,e.wall.openings.Select(o=>o.width+.32f).DefaultIfEmpty(.2f).Max());if(Vector2.Distance(p,roomPlanVertices[e.a==index?e.b:e.a].position)<minimum){message=global::Seaside.LocalizedText.Get("69c4dcd2dae20b71");return false;}}
  roomPlanVertices[index].position=p;foreach(var e in roomPlanEdges.Where(e=>e.a==index||e.b==index))UpdateRoomPlanWall(e);roomPlanDirty=true;return true;
 }
 void PlaceRoomPlanPoint(Vector2 p,int hitPoint,int hitEdge){
  bool create=hitPoint<0;bool connect=roomPlanChain>=0&&(create||RoomPlanCanConnect(roomPlanChain,hitPoint));
  if(!create&&!connect){roomPlanSelected=hitPoint;roomPlanChain=hitPoint;roomPlanLine=-1;return;}
  if(create&&hitEdge>=0){var e=roomPlanEdges[hitEdge];var a=roomPlanVertices[e.a].position;var b=roomPlanVertices[e.b].position;float t=Mathf.Clamp01(Vector2.Dot(p-a,b-a)/(b-a).sqrMagnitude);p=Vector2.Lerp(a,b,t);float at=(t-.5f)*e.wall.width;
   if(t*e.wall.width<.2f||(1-t)*e.wall.width<.2f){message=global::Seaside.LocalizedText.Get("945f5de1e1607c83");return;}
   if(e.wall.openings.Any(o=>Mathf.Abs(o.x-at)<o.width/2+.16f)){message=global::Seaside.LocalizedText.Get("29a6ba07d1ac2369");return;}
  }
  RememberRoomPlan();int point=create?RoomPlanGetVertex(p):hitPoint;
  if(create&&hitEdge>=0)SplitRoomPlanEdge(hitEdge,point);
  if(connect)RoomPlanConnect(roomPlanChain,point);roomPlanSelected=point;roomPlanLine=-1;roomPlanChain=point;roomPlanDirty=true;
 }
 void SplitRoomPlanEdge(int index,int point){
  var e=roomPlanEdges[index];var original=e.wall;float length=original.width;int oldB=e.b;var start=roomPlanVertices[e.a].position;float first=Vector2.Distance(start,roomPlanVertices[point].position);var openings=new List<WindowOpening>(original.openings);original.openings.Clear();
  var second=new InteriorWallData{uid=Guid.NewGuid().ToString("N"),name=original.name,storey=original.storey,position=original.position,height=original.height};foreach(var o in openings){float along=o.x+length/2;if(along<first){o.x=along-first/2;original.openings.Add(o);}else{o.x=along-first-(length-first)/2;second.openings.Add(o);}}
  e.b=point;original.width=first;UpdateRoomPlanWall(e);var next=new RoomPlanEdge{a=point,b=oldB,wall=second};second.width=length-first;roomPlanEdges.Add(next);UpdateRoomPlanWall(next);
 }
 void AddRoomPlanSquare(Vector2 center,float size){
  RememberRoomPlan();var points=new[]{center+new Vector2(-size/2,-size/2),center+new Vector2(size/2,-size/2),center+new Vector2(size/2,size/2),center+new Vector2(-size/2,size/2)};var ids=points.Select(RoomPlanGetVertex).ToArray();for(int i=0;i<4;i++)RoomPlanConnect(ids[i],ids[(i+1)%4]);roomPlanSelected=ids[0];roomPlanChain=-1;roomPlanLine=-1;message=global::Seaside.LocalizedText.Get("352fc0fb2ef46df8")+size+global::Seaside.LocalizedText.Get("bfd4e95f4050edfc");
 }
 void DeleteRoomPlanSelection(){
  if(roomPlanSelected<0&&roomPlanLine<0)return;RememberRoomPlan();var removed=roomPlanSelected>=0?roomPlanEdges.Where(e=>e.a==roomPlanSelected||e.b==roomPlanSelected).ToList():new List<RoomPlanEdge>{roomPlanEdges[roomPlanLine]};foreach(var e in removed){roomPlanEdges.Remove(e);}if(roomPlanSelected>=0)roomPlanVertices[roomPlanSelected].removed=true;roomPlanSelected=roomPlanLine=roomPlanChain=-1;roomPlanDirty=true;message=global::Seaside.LocalizedText.Get("a29fe1b2c11229a3");
 }
 void UndoRoomPlan(){
  if (roomPlanHistory.Count == 0) return;
  LoadRoomPlanGeometry(JsonUtility.FromJson<RoomPlanData>(roomPlanHistory.Pop()));
  roomPlanSelected = roomPlanLine = roomPlanChain = roomPlanDrag = -1;
  roomPlanDirty = roomPlanHistory.Count > 0;
  message = global::Seaside.LocalizedText.Get("ef74dcfb4eb5b1e1");
 }
}
}
