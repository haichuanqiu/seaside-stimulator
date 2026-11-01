using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 int yachtKey,yachtDragControl;bool yachtDragging,yachtDragRecorded;Plane yachtDragPlane;Vector3 yachtDragStart,yachtDragHit;
 bool yachtParameterGesture;
 void RememberYacht(){Remember();}
 void ChangeYachtPoint(int index,Vector3 point){if(index<=0||index>=yachtRoute.points.Count)return;point.y=0;point.x=Mathf.Clamp(point.x,-1000,1000);point.z=Mathf.Clamp(point.z,-1000,1000);yachtSailing=false;yachtLeg=1;yachtRoute.points[index]=point;RefreshYachtLine();}
 void InsertYachtKey(){if(yachtRoute.points.Count>=100)return;RememberYacht();var keys=yachtRoute.points;yachtKey=Mathf.Clamp(yachtKey,0,keys.Count-1);Vector3 next=yachtKey==keys.Count-1?keys[yachtKey]+(keys[yachtKey]-keys[Mathf.Max(0,yachtKey-1)]).normalized*6:(keys[yachtKey]+keys[yachtKey+1])*.5f;keys.Insert(++yachtKey,next);ChangeYachtPoint(yachtKey,next);}
 void DeleteYachtKey(){if(yachtKey==0||yachtRoute.points.Count<=2)return;RememberYacht();yachtRoute.points.RemoveAt(yachtKey);yachtKey=Mathf.Min(yachtKey,yachtRoute.points.Count-1);yachtSailing=false;yachtLeg=1;RefreshYachtLine();}
 int HitYachtKey(Vector2 mouse){int index=-1;float best=14*UIScale;for(int i=0;i<yachtRoute.points.Count;i++){var screen=cam.WorldToScreenPoint(yachtRoute.points[i]+Vector3.up*.3f);float d=Vector2.Distance(mouse,new Vector2(screen.x,screen.y));if(screen.z>0&&d<best){best=d;index=i;}}return index;}
 bool HandleYachtPointer(EventType type,int button,Vector2 mouse){
  if(!yachtPanel||walkMode){if(yachtDragging)StopYachtDrag();return false;}
  int control=GUIUtility.GetControlID(17349282,FocusType.Passive);
  if(type==EventType.MouseDown)yachtParameterGesture=false;
  if(yachtDragging){if(type==EventType.MouseUp&&button==0){StopYachtDrag();return true;}if(type==EventType.MouseDrag&&button==0){if(!OverUI(mouse)&&yachtDragPlane.Raycast(cam.ScreenPointToRay(mouse),out float d)){var point=yachtDragStart+cam.ScreenPointToRay(mouse).GetPoint(d)-yachtDragHit;if((point-yachtRoute.points[yachtKey]).sqrMagnitude>.0000001f){if(!yachtDragRecorded){RememberYacht();yachtDragRecorded=true;}ChangeYachtPoint(yachtKey,point);}}return true;}return false;}
  if(type!=EventType.MouseDown||button!=0||OverUI(mouse))return false;
  int key=HitYachtKey(mouse);if(key<0)return false;yachtKey=key;yachtSailing=false;if(key==0){message="K1 为港口固定起终点";return true;}
  yachtDragStart=yachtRoute.points[key];yachtDragPlane=new Plane(Vector3.up,yachtDragStart+Vector3.up*.3f);if(yachtDragPlane.Raycast(cam.ScreenPointToRay(mouse),out float distance)){yachtDragHit=cam.ScreenPointToRay(mouse).GetPoint(distance);yachtDragging=true;yachtDragRecorded=false;yachtDragControl=control;GUIUtility.hotControl=control;}return true;
 }
 void StopYachtDrag(){if(GUIUtility.hotControl==yachtDragControl)GUIUtility.hotControl=0;yachtDragging=false;yachtDragRecorded=false;}
 void DrawYachtKeys(){if(!yachtPanel||walkMode)return;var keys=yachtRoute.points;for(int i=0;i<keys.Count;i++){DrawBezierScreenLine(keys[i]+Vector3.up*.3f,keys[(i+1)%keys.Count]+Vector3.up*.3f,new Color(.15f,.85f,1));DrawBezierDot(keys[i]+Vector3.up*.3f,i==0?new Color(.4f,1,.65f):i==yachtKey?new Color(1,.75f,.15f):new Color(.15f,.85f,1),i==yachtKey?8:6,i==0?"K1 港口":"K"+(i+1));}if(yachtKey>0){var p=keys[yachtKey]+Vector3.up*.3f;DrawBezierScreenLine(p,p+Vector3.right*.8f,new Color(1,.25f,.2f));DrawBezierScreenLine(p,p+Vector3.forward*.8f,new Color(.2f,.45f,1));}}
 bool DrawYachtInspector(float x){
  if(!MarinaSelected)return false;if(!yachtEditing)return DrawMarinaPositionInspector(x);yachtKey=Mathf.Clamp(yachtKey,0,yachtRoute.points.Count-1);var keys=yachtRoute.points;
  float available=Mathf.Max(160,Screen.height/UIScale-380);float rows=Mathf.Ceil(keys.Count/4f)*30;
  yachtScroll=GUI.BeginScrollView(new Rect(x,235,205,available),yachtScroll,new Rect(0,0,185,rows+880));
  GUI.Label(new Rect(0,0,185,25),"直线航线 · "+keys.Count+" 个 Key",small);
  int next=GUI.SelectionGrid(new Rect(0,32,185,rows),yachtKey,KeyLabels(keys.Count),4,new GUIStyle(button){fixedHeight=0});if(next!=yachtKey){StopYachtDrag();yachtKey=next;yachtParameterGesture=false;}
  float y=rows+44;
  if(GUI.Button(new Rect(0,y,90,32),"新增 Key",button))InsertYachtKey();
  GUI.enabled=yachtKey>0&&keys.Count>2;if(GUI.Button(new Rect(96,y,89,32),"删除 Key",button))DeleteYachtKey();GUI.enabled=true;y+=44;
  GUI.Label(new Rect(0,y,185,42),yachtKey==0?"K1 港口 · 固定起点 / 终点":"位置 · K"+(yachtKey+1)+"（海平面）",small);y+=50;
  var point=keys[yachtKey];var changed=point;
  GUI.enabled=yachtKey>0;
  for(int axis=0;axis<2;axis++){int a=axis==0?0:2;GUI.Label(new Rect(0,y,185,24),(a==0?"横向 X":"纵向 Z")+"  "+point[a].ToString("F3")+" m",small);var anchors=new List<SliderAnchor>();for(int i=0;i<keys.Count;i++)if(i!=yachtKey)anchors.Add(new SliderAnchor(keys[i][a],i==0?"港口":"Key "+(i+1)));changed[a]=FineSlider(new Rect(0,y+29,185,20),point[a],-1000,1000,false,anchors,"yacht:"+yachtKey+":"+a);y+=80;}
  GUI.enabled=true;if((changed-point).sqrMagnitude>.00000001f){if(!yachtParameterGesture){RememberYacht();yachtParameterGesture=true;}ChangeYachtPoint(yachtKey,changed);}
  GUI.Label(new Rect(0,y,185,74),"圆点可选中拖动，水平移动不改高度\n新增 Key 插入当前航段\n蓝色刻度：港口 / 其他 Key\n直线连接，不设入柄 / 出柄",small);y+=88;
  GUI.Label(new Rect(0,y,185,25),"航速  "+yachtRoute.speed.ToString("F1")+" m/s",small);float speed=FineSlider(new Rect(0,y+29,185,20),yachtRoute.speed,.5f,6,false,null,"yachtSpeed");if(Mathf.Abs(speed-yachtRoute.speed)>.00001f){if(!yachtParameterGesture){RememberYacht();yachtParameterGesture=true;}yachtRoute.speed=speed;}y+=80;
  GUI.Label(new Rect(0,y,185,42),"船尾金色驾驶位站满 1 秒\n启航 / 停船",small);y+=52;
  if(GUI.Button(new Rect(0,y,185,32),"登船漫游",button)){StopYachtDrag();BoardYacht();}y+=42;
  if(GUI.Button(new Rect(0,y,185,32),"保存码头与航线",button))SaveLayout("码头与航线已保存");y+=42;
  if(GUI.Button(new Rect(0,y,185,32),"完成编辑航线",button)){StopYachtDrag();yachtEditing=false;RefreshYachtLine();}y+=42;
  if(GUI.Button(new Rect(0,y,185,32),"远海环游航线",button)){RememberYacht();SetOffshoreRoute();}y+=42; GUI.Label(new Rect(0,y,185,55),"经过最后一个 Key 后直线返港\n请绕开岛屿与建筑 · Ctrl+Z 撤销",small);
  GUI.EndScrollView();return true;
 }
}
}
