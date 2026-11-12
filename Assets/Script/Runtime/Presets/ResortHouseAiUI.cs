using System;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void DrawHouseAi(float width,float height){
  var house=HouseAiTarget;if(house==null){houseAiOpen=false;return;}float w=Mathf.Min(1150,width-40),h=height-40,x=(width-w)/2;Panel(new Rect(x,20,w,h));GUI.BeginGroup(new Rect(x+20,35,w-40,h-30));float inner=w-40,left=inner*.45f,right=inner-left-20;
  GUI.Label(new Rect(0,0,inner-140,35),HouseAiStageTitle+" · "+(PlacedNode(house.data.uid)?.name??house.go.name),title);
  if(GUI.Button(new Rect(inner-115,0,115,34),global::Seaside.LocalizedText.Get("16b38790d59b0a31"),button)){houseAiOpen=false;if(Event.current!=null)GUI.FocusControl(null);}
  GUI.Label(new Rect(0,45,inner,32),global::Seaside.LocalizedText.Get("220a9ce337b38d6c")+global::Seaside.LocalizedText.Get("f0129ab31fcffec4")+global::Seaside.LocalizedText.Get("c97854411a1187cf"),small);
  var style=new GUIStyle(GUI.skin.textArea){font=font,fontSize=16,wordWrap=true};float body=h-220;
  houseAiLeftScroll=GUI.BeginScrollView(new Rect(0,92,left,body),houseAiLeftScroll,new Rect(0,0,left-22,1050));float col=left-25,y=0;
  {GUI.Label(new Rect(0,y,col,26),global::Seaside.LocalizedText.Get("374dea1503315817"),small);y+=30;bool rooms=GUI.Toggle(new Rect(0,y,col,30),houseAiRooms,global::Seaside.LocalizedText.Get("b1abf7ac31211721"));y+=34;bool roofs=GUI.Toggle(new Rect(0,y,col,30),houseAiRoofs,global::Seaside.LocalizedText.Get("3c9731b77a4af5aa"));y+=40;if(rooms!=houseAiRooms||roofs!=houseAiRoofs){houseAiRooms=rooms;houseAiRoofs=roofs;houseAiSnapshot=null;houseAiStatus=global::Seaside.LocalizedText.Get("74424a68ebdac3ef");}}
  GUI.Label(new Rect(0,y,col,26),global::Seaside.LocalizedText.Get("48e7b98a339233aa"),small);y+=30;float textH=Mathf.Max(125,style.CalcHeight(new GUIContent(houseAiRequest),col-24));houseAiRequestScroll=GUI.BeginScrollView(new Rect(0,y,col,130),houseAiRequestScroll,new Rect(0,0,col-22,textH));string request=GUI.TextArea(new Rect(0,0,col-22,textH),houseAiRequest,4000,style);GUI.EndScrollView();if(request!=houseAiRequest){houseAiRequest=request;houseAiSnapshot=null;}y+=143;
  bool current=GUI.Toggle(new Rect(0,y,col,30),houseAiCurrent,global::Seaside.LocalizedText.Get("ce09ee2961628012"));if(current!=houseAiCurrent){houseAiCurrent=current;houseAiSnapshot=null;}y+=38;
  string note=global::Seaside.LocalizedText.Get("b387ab4efcb63465");
  GUI.Label(new Rect(0,y,col,88),note,small);y+=98;

  {GUI.Label(new Rect(0,y,col,30),global::Seaside.LocalizedText.Get("ba3dc7f2d3c1633e"),small);y+=34;foreach(int id in HouseAiReferencePresets()){HouseAiChoice(new Rect(0,y,col,30),"house:"+id,ItemSystem.Names[id]);y+=34;}}
  GUI.EndScrollView();float rx=left+20;GUI.Label(new Rect(rx,95,right-180,30),global::Seaside.LocalizedText.Get("6139fd703f052a01"),small);if(GUI.Button(new Rect(inner-170,90,170,34),global::Seaside.LocalizedText.Get("ff6abae1898a9af0"),button))houseAiResult=GUIUtility.systemCopyBuffer;
  float jsonY=135;{if(GUI.Button(new Rect(rx,130,right/2-5,30),houseAiPlanPreview?global::Seaside.LocalizedText.Get("66ffe7b27708cb18"):global::Seaside.LocalizedText.Get("5e67e85f462b6737"),button))houseAiPlanPreview=!houseAiPlanPreview;if(GUI.Button(new Rect(rx+right/2+5,130,right/2-5,30),global::Seaside.LocalizedText.Get("d6f312b8c6171ce3"),button)){var context=HouseAiContext(house);houseAiResult=HouseBlueprintExample(context).ToString();houseAiStatus=global::Seaside.LocalizedText.Get("140931051b0a8196");}jsonY=170;}
  float area=body-(jsonY-90),content=Mathf.Max(area-5,style.CalcHeight(new GUIContent(houseAiResult),right-26));if(houseAiPlanPreview)DrawHouseBlueprintPreview(new Rect(rx,jsonY,right,area));else{houseAiTextScroll=GUI.BeginScrollView(new Rect(rx,jsonY,right,area),houseAiTextScroll,new Rect(0,0,right-22,content));houseAiResult=GUI.TextArea(new Rect(0,0,right-22,content),houseAiResult,100000,style);GUI.EndScrollView();}
  float feedbackWidth=inner-180;float feedbackHeight=Mathf.Max(58,style.CalcHeight(new GUIContent(houseAiStatus),feedbackWidth-24));houseAiFeedbackScroll=GUI.BeginScrollView(new Rect(0,h-130,feedbackWidth,58),houseAiFeedbackScroll,new Rect(0,0,feedbackWidth-22,feedbackHeight));GUI.TextArea(new Rect(0,0,feedbackWidth-22,feedbackHeight),houseAiStatus,style);GUI.EndScrollView();
  var feedbackButton=new GUIStyle(button){fixedHeight=26};if(GUI.Button(new Rect(inner-170,h-130,170,26),global::Seaside.LocalizedText.Get("cc9ffb0718f4d4a5"),feedbackButton))GUIUtility.systemCopyBuffer=houseAiStatus;
  if(GUI.Button(new Rect(inner-170,h-100,170,26),global::Seaside.LocalizedText.Get("96bde9dd2e5e15cb"),feedbackButton))CopyHouseAiFeedback();
  if(GUI.Button(new Rect(0,h-65,left,36),global::Seaside.LocalizedText.Get("ce00ba6edfa7eab6"),button))CopyHouseAiPrompt();
  if(GUI.Button(new Rect(rx,h-65,130,36),global::Seaside.LocalizedText.Get("4a68946cff8b6196"),button)){try{var plan=ParseHouseAiResult(false);houseAiStatus=global::Seaside.LocalizedText.Get("f26aa0455b5845a5")+(plan.warnings.Count>0?global::Seaside.LocalizedText.Get("90782fcd277e171b")+string.Join("；",plan.warnings):"");}catch(Exception e){houseAiStatus=global::Seaside.LocalizedText.Get("5aac4e0a37d89413")+e.Message;}}
  if(GUI.Button(new Rect(rx+140,h-65,right-140,36),global::Seaside.LocalizedText.Get("cec7064d7c2f9b9d"),button))ApplyHouseAi();GUI.EndGroup();
 }
 void HouseAiChoice(Rect rect,string key,string label){bool has=houseAiChoices.Contains(key);bool next=GUI.Toggle(rect,has,label);if(next==has)return;if(next)houseAiChoices.Add(key);else houseAiChoices.Remove(key);houseAiSnapshot=null;}
}
}



