using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[Serializable] public sealed class InteriorWallData {
 public string uid,name="\u5185\u90e8\u5899\u4f53";public int storey;public Vector3 position;public float rotation,width=3,height=3.3f;public List<WindowOpening> openings=new List<WindowOpening>();
 public static void Transform(InteriorWallData wall,Vector3 pivot,Vector2 ratio,Vector3 delta){
  var half=Quaternion.Euler(0,wall.rotation,0)*Vector3.right*(wall.width/2);var a=GroupResizeRules.Point(wall.position-half,pivot,ratio)+delta;var b=GroupResizeRules.Point(wall.position+half,pivot,ratio)+delta;float old=wall.width;wall.position=(a+b)/2;wall.width=(b-a).magnitude;wall.rotation=Mathf.Atan2(-(b-a).z,(b-a).x)*Mathf.Rad2Deg;foreach(var o in wall.openings)o.x*=wall.width/Mathf.Max(.001f,old);
 }
}
public partial class ResortEditor {
 InteriorWallData SelectedInteriorWall {get{var identity=selectedFloor?selectedFloor.GetComponent<InteriorWallIdentity>():null;return identity?CurrentHouse()?.data.interiorWalls.Find(w=>w.uid==identity.uid):null;}}
 void SelectInteriorWall(string id){var house=CurrentHouse();if(house==null)return;foreach(var tag in house.go.GetComponentsInChildren<FloorMembership>(true))if(tag.key=="partition:"+id&&tag.gameObject.activeSelf){SelectChild(new ChildEntry{surface=tag});return;}}
 void DeleteInteriorWall(){var house=CurrentHouse();var wall=SelectedInteriorWall;if(house==null||wall==null)return;Remember();house.data.interiorWalls.Remove(wall);selectedFloor=null;RebuildHouseEnvelope(house);InitializeFloors(house);SelectArea(false,true);message=global::Seaside.LocalizedText.Get("301a119459dbc122");}
 bool DrawInteriorWallInspector(float x){
  var data=SelectedInteriorWall;if(data==null||preview)return false;var house=CurrentHouse();selectedInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),selectedInspectorScroll,new Rect(0,0,185,850));
  GUI.Label(new Rect(0,0,185,28),global::Seaside.LocalizedText.Get("0212e90aae74f945"),small);string name=GUI.TextField(new Rect(0,32,185,28),data.name??"",60);if(name!=data.name){BeginParameterChange();data.name=name;}
  var pos=house.go.transform.TransformPoint(data.position);var next=pos;float y=78;for(int a=0;a<3;a++){GUI.Label(new Rect(0,y,185,23),"XYZ"[a]+"  "+pos[a].ToString("F3")+" m",small);next[a]=FineSlider(new Rect(0,y+28,185,20),pos[a],a==1?-10:-250,a==1?100:250,false,PositionAnchors(a),"partition:"+data.uid+":"+a);y+=76;}
  GUI.Label(new Rect(0,y,185,24),global::Seaside.LocalizedText.Get("5e98582cce8f23b2")+data.rotation.ToString("F1")+"°",small);float turn=FineSlider(new Rect(0,y+28,185,20),Mathf.Repeat(data.rotation,360),0,360,false,null,"partitionAngle");y+=76;
  GUI.Label(new Rect(0,y,185,24),global::Seaside.LocalizedText.Get("7c80a13baa0b5e8e")+data.width.ToString("F2")+" m",small);float width=FineSlider(new Rect(0,y+28,185,20),data.width,1.4f,30,false,null,"partitionWidth");y+=76;
  GUI.Label(new Rect(0,y,185,24),global::Seaside.LocalizedText.Get("49d01f8e17f4db5b")+data.height.ToString("F2")+" m",small);float height=FineSlider(new Rect(0,y+28,185,20),data.height,2.4f,10,false,null,"partitionHeight");y+=80;
  if((next-pos).sqrMagnitude>.0000001f||Mathf.Abs(Mathf.DeltaAngle(turn,data.rotation))>.00001f||Mathf.Abs(width-data.width)>.00001f||Mathf.Abs(height-data.height)>.00001f){BeginParameterChange();float change=height-data.height;data.position=house.go.transform.InverseTransformPoint(next);data.rotation=turn;data.width=width;data.height=height;foreach(var o in data.openings){o.width=Mathf.Min(o.width,width-.32f);o.height=Mathf.Min(o.height,height-.32f);o.x=Mathf.Clamp(o.x,-width/2+o.width/2+.16f,width/2-o.width/2-.16f);o.y=o.door?-height/2+o.height/2:Mathf.Clamp(o.y-change/2,-height/2+o.height/2+.16f,height/2-o.height/2-.16f);}string id=data.uid;RebuildHouseEnvelope(house);InitializeFloors(house);selectedFloor=null;foreach(var tag in house.go.GetComponentsInChildren<FloorMembership>(true))if(tag.key=="partition:"+id&&tag.gameObject.activeSelf){selectedFloor=tag;break;}}
  if(GUI.Button(new Rect(0,y,88,34),global::Seaside.LocalizedText.Get("501ea371b9ba39f5"),button))ChooseWindow(false,true);if(GUI.Button(new Rect(96,y,88,34),global::Seaside.LocalizedText.Get("8e1a437466cb6839"),button))ChooseWindow();y+=45;
  if(GUI.Button(new Rect(0,y,185,34),global::Seaside.LocalizedText.Get("3f19ff0cc1580267"),button))DeleteInteriorWall();GUI.EndScrollView();return true;
 }
}
}
