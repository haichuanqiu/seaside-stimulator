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
  int key=HitYachtKey(mouse);if(key<0)return false;yachtKey=key;yachtSailing=false;if(key==0){message=global::Seaside.LocalizedText.Get("9877f4e896c8f857");return true;}
  yachtDragStart=yachtRoute.points[key];yachtDragPlane=new Plane(Vector3.up,yachtDragStart+Vector3.up*.3f);if(yachtDragPlane.Raycast(cam.ScreenPointToRay(mouse),out float distance)){yachtDragHit=cam.ScreenPointToRay(mouse).GetPoint(distance);yachtDragging=true;yachtDragRecorded=false;yachtDragControl=control;GUIUtility.hotControl=control;}return true;
 }
 void StopYachtDrag(){if(GUIUtility.hotControl==yachtDragControl)GUIUtility.hotControl=0;yachtDragging=false;yachtDragRecorded=false;}
 void DrawYachtKeys(){if(!yachtPanel||walkMode)return;var keys=yachtRoute.points;for(int i=0;i<keys.Count;i++){DrawBezierScreenLine(keys[i]+Vector3.up*.3f,keys[(i+1)%keys.Count]+Vector3.up*.3f,new Color(.15f,.85f,1));DrawBezierDot(keys[i]+Vector3.up*.3f,i==0?new Color(.4f,1,.65f):i==yachtKey?new Color(1,.75f,.15f):new Color(.15f,.85f,1),i==yachtKey?8:6,i==0?global::Seaside.LocalizedText.Get("7ce4773829700c97"):"K"+(i+1));}if(yachtKey>0){var p=keys[yachtKey]+Vector3.up*.3f;DrawBezierScreenLine(p,p+Vector3.right*.8f,new Color(1,.25f,.2f));DrawBezierScreenLine(p,p+Vector3.forward*.8f,new Color(.2f,.45f,1));}}
 bool DrawYachtInspector(float x){
  if(!MarinaSelected)return false;if(!yachtEditing)return DrawMarinaPositionInspector(x);yachtKey=Mathf.Clamp(yachtKey,0,yachtRoute.points.Count-1);var keys=yachtRoute.points;
  float available=Mathf.Max(160,Screen.height/UIScale-380);float rows=Mathf.Ceil(keys.Count/4f)*30;
  yachtScroll=GUI.BeginScrollView(new Rect(x,235,205,available),yachtScroll,new Rect(0,0,185,rows+880));
  GUI.Label(new Rect(0,0,185,25),global::Seaside.LocalizedText.Get("30e2e3805f97d7e6")+keys.Count+global::Seaside.LocalizedText.Get("e155cf3333ed6496"),small);
  int next=GUI.SelectionGrid(new Rect(0,32,185,rows),yachtKey,KeyLabels(keys.Count),4,new GUIStyle(button){fixedHeight=0});if(next!=yachtKey){StopYachtDrag();yachtKey=next;yachtParameterGesture=false;}
  float y=rows+44;
  if(GUI.Button(new Rect(0,y,90,32),global::Seaside.LocalizedText.Get("8eecddb10a7ad58a"),button))InsertYachtKey();
  GUI.enabled=yachtKey>0&&keys.Count>2;if(GUI.Button(new Rect(96,y,89,32),global::Seaside.LocalizedText.Get("06cbd1b8eb3c8f84"),button))DeleteYachtKey();GUI.enabled=true;y+=44;
  GUI.Label(new Rect(0,y,185,42),yachtKey==0?global::Seaside.LocalizedText.Get("f44db6c9a97ac649"):global::Seaside.LocalizedText.Get("20eeb68f88846ccf")+(yachtKey+1)+global::Seaside.LocalizedText.Get("c3d52288d5df9b2f"),small);y+=50;
  var point=keys[yachtKey];var changed=point;
  GUI.enabled=yachtKey>0;
  for(int axis=0;axis<2;axis++){int a=axis==0?0:2;GUI.Label(new Rect(0,y,185,24),(a==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):global::Seaside.LocalizedText.Get("c85ed09e33b301df"))+"  "+point[a].ToString("F3")+" m",small);var anchors=new List<SliderAnchor>();for(int i=0;i<keys.Count;i++)if(i!=yachtKey)anchors.Add(new SliderAnchor(keys[i][a],i==0?global::Seaside.LocalizedText.Get("5cc1444ad44d1ec2"):"Key "+(i+1)));changed[a]=FineSlider(new Rect(0,y+29,185,20),point[a],-1000,1000,false,anchors,"yacht:"+yachtKey+":"+a);y+=80;}
  GUI.enabled=true;if((changed-point).sqrMagnitude>.00000001f){if(!yachtParameterGesture){RememberYacht();yachtParameterGesture=true;}ChangeYachtPoint(yachtKey,changed);}
  GUI.Label(new Rect(0,y,185,74),global::Seaside.LocalizedText.Get("001062d36daa101f"),small);y+=88;
  GUI.Label(new Rect(0,y,185,25),global::Seaside.LocalizedText.Get("4435b83a6c209341")+yachtRoute.speed.ToString("F1")+" m/s",small);float speed=FineSlider(new Rect(0,y+29,185,20),yachtRoute.speed,.5f,6,false,null,"yachtSpeed");if(Mathf.Abs(speed-yachtRoute.speed)>.00001f){if(!yachtParameterGesture){RememberYacht();yachtParameterGesture=true;}yachtRoute.speed=speed;}y+=80;
  GUI.Label(new Rect(0,y,185,42),global::Seaside.LocalizedText.Get("1f06c1742e46fdc0"),small);y+=52;
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("87fb5ee86b645668"),button)){StopYachtDrag();BoardYacht();}y+=42;
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("b1c9818f94f95fac"),button))SaveLayout(global::Seaside.LocalizedText.Get("5fb3779ca8a5cedf"));y+=42;
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("a1e9231d6148b411"),button)){StopYachtDrag();yachtEditing=false;RefreshYachtLine();}y+=42;
  if(GUI.Button(new Rect(0,y,185,32),global::Seaside.LocalizedText.Get("55f2b9230ccfae45"),button)){RememberYacht();SetOffshoreRoute();}y+=42; GUI.Label(new Rect(0,y,185,55),global::Seaside.LocalizedText.Get("901ac6aace2bb071"),small);
  GUI.EndScrollView();return true;
 }
}
}
