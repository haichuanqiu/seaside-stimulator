using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool DrawRoomBlockInspector(float x){
  if(preview||selectedBlock==null||!room)return false;var house=CurrentHouse();if(house==null)return false;
  selectedInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),selectedInspectorScroll,new Rect(0,0,185,940));
  GUI.Label(new Rect(0,0,185,50),BlockName(selectedBlock)+global::Seaside.LocalizedText.Get("a0caac2c52d2a78c"),small);
  var position=house.go.transform.TransformPoint(selectedBlock.origin);var next=position;
  for(int i=0;i<3;i++){int a=i==0?0:i==1?2:1;GUI.Label(new Rect(0,60+i*80,185,24),(a==0?global::Seaside.LocalizedText.Get("dc8f8a64ca4dbcf1"):a==2?global::Seaside.LocalizedText.Get("c85ed09e33b301df"):global::Seaside.LocalizedText.Get("3eec2b5797f3e0ed"))+"  "+position[a].ToString("F3")+" m",small);next[a]=FineSlider(new Rect(0,89+i*80,185,20),position[a],-100,250,false,PositionAnchors(a),"block:"+BlockUid(selectedBlock)+":"+a);}
  var size=selectedBlock.size;GUI.Label(new Rect(0,305,185,24),global::Seaside.LocalizedText.Get("f633fa0a1a8fa9af")+size.x.ToString("F2")+" m",small);float width=FineSlider(new Rect(0,334,185,20),size.x,.5f,30,false,null,"blockWidth");GUI.Label(new Rect(0,385,185,24),global::Seaside.LocalizedText.Get("c65edcc5ba091688")+size.z.ToString("F2")+" m",small);float depth=FineSlider(new Rect(0,414,185,20),size.z,.5f,30,false,null,"blockDepth");GUI.Label(new Rect(0,465,185,24),global::Seaside.LocalizedText.Get("dced2450f2943486")+size.y.ToString("F2")+" m",small);float h=FineSlider(new Rect(0,494,185,20),size.y,2,10,false,null,"blockHeight");
  if((next-position).sqrMagnitude>.0000001f||Mathf.Abs(width-size.x)>.00001f||Mathf.Abs(depth-size.z)>.00001f||Mathf.Abs(h-size.y)>.00001f){BeginParameterChange();selectedBlock.size=new Vector3(size.x,h,size.z);TransformRoomBlock(next-position,new Vector2(width/size.x,depth/size.z));}
  GUI.Label(new Rect(0, 545, 185, 24), global::Seaside.LocalizedText.Get("5e98582cce8f23b2") + selectedBlock.rotation.ToString("0.##") + "°", small);
  float angle = FineSlider(new Rect(0, 574, 185, 20), selectedBlock.rotation, 0, 360, false, null, "blockRotation");
  if (Mathf.Abs(Mathf.DeltaAngle(selectedBlock.rotation, angle)) > .0001f) RotateRoomBlock(angle, true);
  DrawHierarchyRepositionButton(new Rect(0,630,185,34));
  if(GUI.Button(new Rect(0,680,185,34),global::Seaside.LocalizedText.Get("2ca7aa50b1af3e20"),button)){Delete();GUI.EndScrollView();return true;}
  var layers=Layers(house.data);GUI.Label(new Rect(0,730,185,24),global::Seaside.LocalizedText.Get("38db23e17db86c1d"),small);
  for(int i=0;i<layers.Count;i++)if(GUI.Button(new Rect(i%2*95,761+i/2*35,88,31),LayerName(layers[i],i),button)){Remember();selectedBlock.storey=layers[i].id==RoofStoreyId?AutoStorey(house,selectedBlock.origin.y):layers[i].id;InitializeFloors(house);}
  GUI.EndScrollView();return true;
 }
}
}
