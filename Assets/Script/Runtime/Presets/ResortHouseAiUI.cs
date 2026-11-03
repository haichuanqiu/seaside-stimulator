using System;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void DrawHouseAi(float width,float height){
  var house=HouseAiTarget;if(house==null){houseAiOpen=false;return;}float w=Mathf.Min(1150,width-40),h=height-40,x=(width-w)/2;Panel(new Rect(x,20,w,h));GUI.BeginGroup(new Rect(x+20,35,w-40,h-30));float inner=w-40,left=inner*.45f,right=inner-left-20;
  GUI.Label(new Rect(0,0,inner-140,35),HouseAiStageTitle+" · "+(PlacedNode(house.data.uid)?.name??house.go.name),title);
  if(GUI.Button(new Rect(inner-115,0,115,34),"返回编辑",button)){houseAiOpen=false;if(Event.current!=null)GUI.FocusControl(null);}
  GUI.Label(new Rect(0,45,inner,32),"编辑范围已锁定为当前展示的"+"房屋"+"；切换目标请返回对应层级。",small);
  var style=new GUIStyle(GUI.skin.textArea){font=font,fontSize=16,wordWrap=true};float body=h-220;
  houseAiLeftScroll=GUI.BeginScrollView(new Rect(0,92,left,body),houseAiLeftScroll,new Rect(0,0,left-22,1050));float col=left-25,y=0;
  {GUI.Label(new Rect(0,y,col,26),"允许 AI 编辑的零件 · 由你选择",small);y+=30;bool rooms=GUI.Toggle(new Rect(0,y,col,30),houseAiRooms,"外观体块（含楼层）");y+=34;bool roofs=GUI.Toggle(new Rect(0,y,col,30),houseAiRoofs,"屋顶");y+=40;if(rooms!=houseAiRooms||roofs!=houseAiRoofs){houseAiRooms=rooms;houseAiRoofs=roofs;houseAiSnapshot=null;houseAiStatus="零件选择已改变，请重新复制提示词；未勾选部分会保留。";}}
  GUI.Label(new Rect(0,y,col,26),"本步骤的编辑需求",small);y+=30;float textH=Mathf.Max(125,style.CalcHeight(new GUIContent(houseAiRequest),col-24));houseAiRequestScroll=GUI.BeginScrollView(new Rect(0,y,col,130),houseAiRequestScroll,new Rect(0,0,col-22,textH));string request=GUI.TextArea(new Rect(0,0,col-22,textH),houseAiRequest,4000,style);GUI.EndScrollView();if(request!=houseAiRequest){houseAiRequest=request;houseAiSnapshot=null;}y+=143;
  bool current=GUI.Toggle(new Rect(0,y,col,30),houseAiCurrent,"参考本步骤已有布局（可不选）");if(current!=houseAiCurrent){houseAiCurrent=current;houseAiSnapshot=null;}y+=38;
  string note="只修改勾选的零件，未勾选部分保留。允许穿模、悬空和体块不相连，生成后可手动调整。改层高时原物品随所属楼层平移；不能删除仍有内容的楼层。";
  GUI.Label(new Rect(0,y,col,88),note,small);y+=98;

  {GUI.Label(new Rect(0,y,col,30),"简要房体参考 · 可多选",small);y+=34;foreach(int id in HouseAiReferencePresets()){HouseAiChoice(new Rect(0,y,col,30),"house:"+id,ResortItemCatalog.Names[id]);y+=34;}}
  GUI.EndScrollView();float rx=left+20;GUI.Label(new Rect(rx,95,right-180,30),"粘贴本步骤 JSON",small);if(GUI.Button(new Rect(inner-170,90,170,34),"从剪贴板粘贴",button))houseAiResult=GUIUtility.systemCopyBuffer;
  float jsonY=135;{if(GUI.Button(new Rect(rx,130,right/2-5,30),houseAiPlanPreview?"返回 JSON":"平面预览",button))houseAiPlanPreview=!houseAiPlanPreview;if(GUI.Button(new Rect(rx+right/2+5,130,right/2-5,30),"填入本地示例",button)){var context=HouseAiContext(house);houseAiResult=HouseBlueprintExample(context).ToString();houseAiStatus="已填入当前生成方式的示例，仅供预览；应用前仍需复制提示词锁定范围。";}jsonY=170;}
  float area=body-(jsonY-90),content=Mathf.Max(area-5,style.CalcHeight(new GUIContent(houseAiResult),right-26));if(houseAiPlanPreview)DrawHouseBlueprintPreview(new Rect(rx,jsonY,right,area));else{houseAiTextScroll=GUI.BeginScrollView(new Rect(rx,jsonY,right,area),houseAiTextScroll,new Rect(0,0,right-22,content));houseAiResult=GUI.TextArea(new Rect(0,0,right-22,content),houseAiResult,100000,style);GUI.EndScrollView();}
  float feedbackWidth=inner-180;float feedbackHeight=Mathf.Max(58,style.CalcHeight(new GUIContent(houseAiStatus),feedbackWidth-24));houseAiFeedbackScroll=GUI.BeginScrollView(new Rect(0,h-130,feedbackWidth,58),houseAiFeedbackScroll,new Rect(0,0,feedbackWidth-22,feedbackHeight));GUI.TextArea(new Rect(0,0,feedbackWidth-22,feedbackHeight),houseAiStatus,style);GUI.EndScrollView();
  var feedbackButton=new GUIStyle(button){fixedHeight=26};if(GUI.Button(new Rect(inner-170,h-130,170,26),"复制完整反馈",feedbackButton))GUIUtility.systemCopyBuffer=houseAiStatus;
  if(GUI.Button(new Rect(inner-170,h-100,170,26),"复制报错给 AI",feedbackButton))CopyHouseAiFeedback();
  if(GUI.Button(new Rect(0,h-65,left,36),"复制本步骤的精简提示词",button))CopyHouseAiPrompt();
  if(GUI.Button(new Rect(rx,h-65,130,36),"仅校验方案",button)){try{var plan=ParseHouseAiResult(false);houseAiStatus="本步骤校验通过，可应用。其他编辑范围不会被覆盖。"+(plan.warnings.Count>0?"\n提示："+string.Join("；",plan.warnings):"");}catch(Exception e){houseAiStatus="校验失败："+e.Message;}}
  if(GUI.Button(new Rect(rx+140,h-65,right-140,36),"仅应用本步骤 · 可撤销",button))ApplyHouseAi();GUI.EndGroup();
 }
 void HouseAiChoice(Rect rect,string key,string label){bool has=houseAiChoices.Contains(key);bool next=GUI.Toggle(rect,has,label);if(next==has)return;if(next)houseAiChoices.Add(key);else houseAiChoices.Remove(key);houseAiSnapshot=null;}
}
}



