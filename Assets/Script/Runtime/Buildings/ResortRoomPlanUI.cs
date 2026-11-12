using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static void RoomPlanDrawLine(Vector2 a,Vector2 b,Color color,float width){
  GUI.color=color;if(Mathf.Abs(a.x-b.x)<.1f)GUI.DrawTexture(new Rect(a.x-width/2,Mathf.Min(a.y,b.y),width,Mathf.Abs(a.y-b.y)),Texture2D.whiteTexture);else if(Mathf.Abs(a.y-b.y)<.1f)GUI.DrawTexture(new Rect(Mathf.Min(a.x,b.x),a.y-width/2,Mathf.Abs(a.x-b.x),width),Texture2D.whiteTexture);else{int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a,b)/1.5f),1,1200);for(int i=0;i<=steps;i++){var p=Vector2.Lerp(a,b,(float)i/steps);GUI.DrawTexture(new Rect(p.x-width/2,p.y-width/2,width,width),Texture2D.whiteTexture);}}GUI.color=Color.white;
 }
 void DrawRoomPlan(float width,float height){
  var house=RoomPlanHouse;if(house==null)return;UpdateRoomPlanCamera();Panel(new Rect(0,0,width,86));GUI.Label(new Rect(24,12,width-390,35),global::Seaside.LocalizedText.Get("47ffa71c2d7f98b9")+(ActualLayers(house.data).FindIndex(f=>f.id==roomPlanStorey)+1)+global::Seaside.LocalizedText.Get("396b6c05fce66524"),title);GUI.Label(new Rect(25,51,width-350,25),global::Seaside.LocalizedText.Get("3fc192ce5f9d6d7d")+roomPlanWallHeight.ToString("0.##")+" m",small);
  if(GUI.Button(new Rect(width-330,24,90,36),global::Seaside.LocalizedText.Get("926a50b98ece2667"),button)){UndoRoomPlan();return;}if(GUI.Button(new Rect(width-230,24,90,36),global::Seaside.LocalizedText.Get("6124b3799053ab86"),button)){FlushRoomPlan();SaveLayout(global::Seaside.LocalizedText.Get("fbfbe7029fca1a6d"));}if(GUI.Button(new Rect(width-130,24,110,36),global::Seaside.LocalizedText.Get("5cd7acce18a6adb4"),button))ExitRoomPlan();if(!roomPlanMode)return;
  Panel(new Rect(12,100,250,height-158));GUI.Label(new Rect(27,114,220,28),global::Seaside.LocalizedText.Get("84242ecf8c58637f"),title);
  bool draw=GUI.Toggle(new Rect(26,158,219,36),roomPlanDraw,global::Seaside.LocalizedText.Get("d4b4f30dc456941c"),button);bool edit=GUI.Toggle(new Rect(26,201,219,36),!roomPlanDraw,global::Seaside.LocalizedText.Get("39a5799dc71a6178"),button);if(draw!=roomPlanDraw||edit==roomPlanDraw){roomPlanDraw=draw!=roomPlanDraw?draw:!edit;roomPlanChain=-1;}
  snap=GUI.Toggle(new Rect(27,252,220,28),snap,global::Seaside.LocalizedText.Get("f7d26fe2989cc013"));GUI.Label(new Rect(27,288,220,95),roomPlanDraw?global::Seaside.LocalizedText.Get("75035b74576d48db"):global::Seaside.LocalizedText.Get("0a5ea4967def6aca"),small);
  GUI.Label(new Rect(27,397,220,28),global::Seaside.LocalizedText.Get("4878a98ad6894162"),small);
  int n=0;foreach(float size in new[]{2f,4f,6f}){var r=new Rect(26,434+n*45,219,36);GUI.Box(r,"□   "+size+" × "+size+global::Seaside.LocalizedText.Get("a8e71fa55ba52733"),button);var ev=Event.current;if(ev.type==EventType.MouseDown&&ev.button==0&&r.Contains(ev.mousePosition)){roomPlanTemplate=size;roomPlanChain=-1;roomPlanDrag=-1;roomPlanDownPoint=-2;ev.Use();}n++;}
  GUI.enabled=roomPlanSelected>=0||roomPlanLine>=0;if(GUI.Button(new Rect(26,583,219,36),global::Seaside.LocalizedText.Get("e88f7878d8155408"),button))DeleteRoomPlanSelection();GUI.enabled=true;
  if(GUI.Button(new Rect(26,628,219,36),global::Seaside.LocalizedText.Get("b218a56ccd59e2d7"),button))FrameRoomPlan();GUI.Label(new Rect(27,677,220,90),global::Seaside.LocalizedText.Get("3101cefd9c41ab38"),small);
  var gridChoices = house.data.blocks.Where(block => block.storey == roomPlanStorey).ToList();
  int gridIndex = gridChoices.IndexOf(roomPlanGridBlock) + 1;
  GUI.Label(new Rect(27, 754, 220, 22), global::Seaside.LocalizedText.Get("d7b02066f50d6660"), small);
  GUI.Label(new Rect(62, 781, 145, 30), gridIndex == 0 ? global::Seaside.LocalizedText.Get("a4aefb29784ac9ac") : BlockName(gridChoices[gridIndex - 1]), small);
  int choiceCount = gridChoices.Count + 1;
  GUI.enabled = choiceCount > 1;
  if (GUI.Button(new Rect(26, 778, 32, 34), "‹", button)) gridIndex = (gridIndex + choiceCount - 1) % choiceCount;
  if (GUI.Button(new Rect(213, 778, 32, 34), "›", button)) gridIndex = (gridIndex + 1) % choiceCount;
  GUI.enabled = true;
  roomPlanGridBlock = gridIndex == 0 ? null : gridChoices[gridIndex - 1];
  var gridOrigin = RoomPlanGridOrigin;
  var canvas=RoomPlanCanvas;GUI.BeginGroup(canvas);var origin=canvas.position;
  var gridBounds = new Bounds();
  bool firstCorner = true;
  foreach (var corner in new[]{canvas.min, new Vector2(canvas.xMax,canvas.yMin), canvas.max, new Vector2(canvas.xMin,canvas.yMax)}){
   if (!RoomPlanLocal(corner, out var local)) continue;
   var p = RoomPlanGridDirection(local - gridOrigin, true);
   if (firstCorner){gridBounds = new Bounds(p, Vector3.zero); firstCorner = false;}
   else gridBounds.Encapsulate(p);
  }
  if (!firstCorner){
   float step = roomPlanZoom > 35 ? 5 : roomPlanZoom > 12 ? 1 : .5f;
   var min = gridBounds.min;
   var max = gridBounds.max;
   Vector2 ScreenGrid(float x,float y) => RoomPlanScreen(gridOrigin + RoomPlanGridDirection(new Vector2(x,y),false)) - origin;
   var color = new Color(.13f,.23f,.25f,.35f);
   for (float x = Mathf.Ceil(min.x / step) * step; x <= max.x; x += step)
    RoomPlanDrawLine(ScreenGrid(x,min.y),ScreenGrid(x,max.y),color,1);
   for (float y = Mathf.Ceil(min.y / step) * step; y <= max.y; y += step)
    RoomPlanDrawLine(ScreenGrid(min.x,y),ScreenGrid(max.x,y),color,1);
  }
  foreach (var (a, b) in roomPlanShellWalls) RoomPlanDrawLine(RoomPlanScreen(a)-origin, RoomPlanScreen(b)-origin, new Color(.45f,.55f,.57f), 2);
  for(int i=0;i<roomPlanEdges.Count;i++){var e=roomPlanEdges[i];var a=RoomPlanScreen(roomPlanVertices[e.a].position)-origin;var b=RoomPlanScreen(roomPlanVertices[e.b].position)-origin;RoomPlanDrawLine(a,b,i==roomPlanLine?new Color(1,.72f,.27f):new Color(.4f,.9f,.8f),3);var mid=(a+b)/2;GUI.Label(new Rect(mid.x+6,mid.y+5,85,24),e.wall.width.ToString("0.##")+" m",small);}
  if(roomPlanTemplate>0&&RoomPlanLocal(roomPlanPointer,out var center)){center=RoomPlanSnap(center, false);var corners=new[]{center+new Vector2(-1,-1)*roomPlanTemplate/2,center+new Vector2(1,-1)*roomPlanTemplate/2,center+new Vector2(1,1)*roomPlanTemplate/2,center+new Vector2(-1,1)*roomPlanTemplate/2};for(int i=0;i<4;i++)RoomPlanDrawLine(RoomPlanScreen(corners[i])-origin,RoomPlanScreen(corners[(i+1)%4])-origin,Color.yellow,3);}
  if(roomPlanChain>=0&&roomPlanDraw&&canvas.Contains(roomPlanPointer)&&RoomPlanLocal(roomPlanPointer,out var end))RoomPlanDrawLine(RoomPlanScreen(roomPlanVertices[roomPlanChain].position)-origin,RoomPlanScreen(RoomPlanSnap(end))-origin,new Color(1,.8f,.3f),2);
  for(int i=0;i<roomPlanVertices.Count;i++){if(roomPlanVertices[i].removed)continue;var p=RoomPlanScreen(roomPlanVertices[i].position)-origin;GUI.color=i==roomPlanSelected||i==roomPlanChain?new Color(1,.75f,.25f):Color.white;GUI.DrawTexture(new Rect(p.x-6,p.y-6,12,12),Texture2D.whiteTexture);GUI.color=new Color(.06f,.2f,.22f);GUI.DrawTexture(new Rect(p.x-2,p.y-2,4,4),Texture2D.whiteTexture);GUI.color=Color.white;}
  GUI.EndGroup();Panel(new Rect(0,height-43,width,43));GUI.Label(new Rect(22,height-34,width-40,30),message,small);
 }
}
}
