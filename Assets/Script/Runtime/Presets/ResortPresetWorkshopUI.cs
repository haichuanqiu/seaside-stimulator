using System;
using System.Linq;
using System.Globalization;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 readonly System.Collections.Generic.Dictionary<string,string> presetNumberDrafts=new System.Collections.Generic.Dictionary<string,string>();
 void DrawPlayerPresetLibrary(float width,float height){
  float w=820,h=Mathf.Min(730,height-50),x=(width-w)/2,y=(height-h)/2;Panel(new Rect(x,y,w,h));GUI.BeginGroup(new Rect(x+20,y+15,w-40,h-30));
  GUI.Label(new Rect(0,0,500,35),global::Seaside.LocalizedText.Get("bd1950945600419c"),title);if(GUI.Button(new Rect(690,0,90,34),global::Seaside.LocalizedText.Get("3fd47edce45b3603"),button))presetLibrary=false;
  if(GUI.Button(new Rect(0,50,180,36),global::Seaside.LocalizedText.Get("a61bc16ca0f60769"),button))OpenPresetWorkshop();
  if(presetDraft!=null&&GUI.Button(new Rect(190,50,180,36),global::Seaside.LocalizedText.Get("28051c76a61dc4d4"),button)){var draft=AssemblyProtocol.Copy(presetDraft);var saved=presetSavedState;OpenPresetWorkshop(draft);presetSavedState=saved;}
  if(selected?.data.assembly!=null&&GUI.Button(new Rect(380,50,220,36),global::Seaside.LocalizedText.Get("a6ee17dc13a09760"),button))OpenPresetWorkshop(selected.data.assembly);
  GUI.Label(new Rect(0,100,780,45),PlayerPresets.Error??global::Seaside.LocalizedText.Get("10b0128c1225c982"),small);
  var list=PlayerPresets.Presets.ToArray();float available=h-220;presetLibraryScroll=GUI.BeginScrollView(new Rect(0,150,780,available),presetLibraryScroll,new Rect(0,0,755,Mathf.Max(available,list.Length*64)));
  for(int i=0;i<list.Length;i++){var p=list[i];float row=i*64;GUI.Label(new Rect(0,row,390,48),p.name+"\n"+p.parts.Count+global::Seaside.LocalizedText.Get("77bf40283f1b0fda"),small);if(GUI.Button(new Rect(410,row,150,36),global::Seaside.LocalizedText.Get("051836569928a9f9"),button))OpenPresetWorkshop(p);if(GUI.Button(new Rect(575,row,160,36),global::Seaside.LocalizedText.Get("f988aaf0f22ea751"),button))ChoosePlayerPreset(p);}GUI.EndScrollView();
  if(list.Length==0)GUI.Label(new Rect(0,155,700,70),global::Seaside.LocalizedText.Get("c5ccd3ec5f4174d6"),small);GUI.EndGroup();
 }
 void DrawPresetWorkshop(float width,float height){
  DrawPresetGizmos();Panel(new Rect(0,0,width,88));
  GUI.Label(new Rect(24,14,340,35),global::Seaside.LocalizedText.Get("166bc30ecc7ed595")+(PresetDirty?global::Seaside.LocalizedText.Get("b9c47d16cedf45c0"):""),title);
  GUI.Label(new Rect(25,53,650,25),global::Seaside.LocalizedText.Get("33029f908ce8af95"),small);
  if(GUI.Button(new Rect(width-550,24,90,36),global::Seaside.LocalizedText.Get("926a50b98ece2667"),button))UndoPreset();
  if(GUI.Button(new Rect(width-450,24,100,36),global::Seaside.LocalizedText.Get("25aed76f50a62603"),button))FramePreset();
  if(GUI.Button(new Rect(width-340,24,100,36),global::Seaside.LocalizedText.Get("3ab57dd1e321f912"),button))SavePresetDraft(false);
  if(GUI.Button(new Rect(width-230,24,100,36),global::Seaside.LocalizedText.Get("8ce158b4e774ce5f"),button))SavePresetDraft(true);
  if(GUI.Button(new Rect(width-120,24,100,36),global::Seaside.LocalizedText.Get("12b769ed7538078c"),button)){ClosePresetWorkshop();return;}
  Panel(new Rect(12,100,250,height-154));Panel(new Rect(width-278,100,266,height-154));
  GUI.Label(new Rect(27,110,220,24),global::Seaside.LocalizedText.Get("5fe110aa6d1dca31"),small);GUI.SetNextControlName("preset-name");string name=GUI.TextField(new Rect(26,139,220,30),presetDraft.name,60);if(name!=presetDraft.name){BeginPresetGesture();presetDraft.name=name;}
  GUI.Label(new Rect(27,180,220,24),global::Seaside.LocalizedText.Get("97dc0d0567f6b832"),small);for(int i=0;i<7;i++)if(GUI.Button(new Rect(26+i%2*112,209+i/2*39,106,34),AssemblyProtocol.Labels[i],button))AddPresetPart(AssemblyProtocol.Types[i]);
  GUI.Label(new Rect(27,377,220,24),global::Seaside.LocalizedText.Get("d861ecbd02179316")+presetDraft.parts.Count+" / 128",small);
  var rows=PresetTreeRows();float listH=height-570;presetListScroll=GUI.BeginScrollView(new Rect(26,407,225,listH),presetListScroll,new Rect(0,0,204,Mathf.Max(listH,rows.Length*38)));
  for(int i=0;i<rows.Length;i++){var p=rows[i];int depth=0;for(var parent=presetDraft.parts.Find(n=>n.id==p.parent);parent!=null;parent=presetDraft.parts.Find(n=>n.id==parent.parent))depth++;var old=GUI.backgroundColor;if(p.id==presetPartId)GUI.backgroundColor=new Color(.25f,.65f,.58f);if(GUI.Button(new Rect(0,i*38,201,33),new string(' ',Mathf.Min(depth,8)*2)+(p.primitive=="Group"?"▸ ":"")+p.name,button))SelectPresetPart(p.id);GUI.backgroundColor=old;}GUI.EndScrollView();
  GUI.Label(new Rect(27,height-150,220,85),global::Seaside.LocalizedText.Get("5e96554df65ff3e1"),small);
  presetSnap=GUI.Toggle(new Rect(width-270,60,250,24),presetSnap,global::Seaside.LocalizedText.Get("64ef9c160f5491ca"));
  DrawPresetPartInspector(width-260,height);
  Panel(new Rect(0,height-40,width,40));GUI.Label(new Rect(22,height-32,width-40,30),presetStatus,small);
 }
 AssemblyPart[] PresetTreeRows(){var result=new System.Collections.Generic.List<AssemblyPart>();Action<string> append=null;append=parent=>{foreach(var p in presetDraft.parts.Where(n=>(n.parent??"")==parent)){result.Add(p);append(p.id);}};append("");return result.ToArray();}
 float PresetNumber(float x,ref float y,string label,float value,float min,float max,string key){
  GUI.Label(new Rect(x,y,135,24),label,small);GUI.SetNextControlName("preset-number:"+key);string control="preset-number:"+key;string draftKey=presetPartId+":"+key;string current=value.ToString("0.###",CultureInfo.InvariantCulture);if(GUI.GetNameOfFocusedControl()==control&&presetNumberDrafts.TryGetValue(draftKey,out var draft))current=draft;string next=GUI.TextField(new Rect(x+138,y,95,24),current,16);presetNumberDrafts[draftKey]=next;float result=value;
  if(next!=current&&float.TryParse(next,NumberStyles.Float,CultureInfo.InvariantCulture,out float parsed)&&!float.IsNaN(parsed)&&!float.IsInfinity(parsed))result=Mathf.Clamp(parsed,min,max);
  float slider=FineSlider(new Rect(x,y+31,233,20),value,min,max,false,null,"preset:"+presetPartId+":"+key);if(Mathf.Abs(slider-value)>.000001f)result=slider;y+=68;return result;
 }
 void DrawPresetPartInspector(float x,float height){
  var p=PresetPart;if(p==null){GUI.Label(new Rect(x,116,230,90),global::Seaside.LocalizedText.Get("7c810dbbe8c05f98"),small);return;}
  float available=height-180;presetInspectorScroll=GUI.BeginScrollView(new Rect(x,115,250,available),presetInspectorScroll,new Rect(0,0,233,presetParentMenu?1200+presetDraft.parts.Count*36:1120));float y=0;
  GUI.Label(new Rect(0,y,233,25),p.primitive=="Group"?global::Seaside.LocalizedText.Get("399ee69347726cee"):global::Seaside.LocalizedText.Get("f5f1f4ae4b219d11")+p.primitive,small);y+=30;GUI.SetNextControlName("preset-part-name");string name=GUI.TextField(new Rect(0,y,233,28),p.name,60);if(name!=p.name){BeginPresetGesture();p.name=name;presetTransforms[p.id].name=name;}y+=40;
  if(GUI.Button(new Rect(0,y,112,34),global::Seaside.LocalizedText.Get("63d90d977348ab1f"),button))DuplicatePresetPart();if(GUI.Button(new Rect(120,y,112,34),global::Seaside.LocalizedText.Get("2ba2d8e3541c24f9"),button))DeletePresetPart();y+=44;
  if(GUI.Button(new Rect(0,y,233,34),presetDragMode?global::Seaside.LocalizedText.Get("fde737419794d571"):global::Seaside.LocalizedText.Get("c86e2fb7b39ccb74"),button)){presetDragMode=!presetDragMode;EndPresetDrag();}y+=45;
  GUI.Label(new Rect(0,y,233,24),global::Seaside.LocalizedText.Get("86f4541f52877e0d"),small);y+=27;var pos=p.position;var rot=p.rotation;var size=p.scale;
  for(int i=0;i<3;i++)pos[i]=PresetNumber(0,ref y,"XYZ"[i]+global::Seaside.LocalizedText.Get("6c5014f752e8d3d1"),pos[i],-100,100,"pos"+i);
  GUI.Label(new Rect(0,y,233,24),global::Seaside.LocalizedText.Get("ec1ad470e0ad2628"),small);y+=27;for(int i=0;i<3;i++)rot[i]=PresetNumber(0,ref y,"XYZ"[i]+global::Seaside.LocalizedText.Get("b3deb03d27414743"),rot[i],-180,360,"rot"+i);
  GUI.Label(new Rect(0,y,233,24),global::Seaside.LocalizedText.Get("d6dc38765329b5c3"),small);y+=27;for(int i=0;i<3;i++)size[i]=PresetNumber(0,ref y,"XYZ"[i]+global::Seaside.LocalizedText.Get("776cef3b07387935"),size[i],.02f,100,"scale"+i);
  if(pos!=p.position||rot!=p.rotation||size!=p.scale){BeginPresetGesture();p.position=pos;p.rotation=rot;p.scale=size;UpdatePresetPose(p);}
  if(p.primitive!="Group"){
   GUI.Label(new Rect(0,y,100,25),global::Seaside.LocalizedText.Get("e608d0263a57873b"),small);presetColorText=GUI.TextField(new Rect(105,y,128,26),presetColorText??p.color,7);y+=35;
   if(GUI.Button(new Rect(0,y,233,32),global::Seaside.LocalizedText.Get("738923dd2628fa06"),button)){if(presetColorText.Length==7&&ColorUtility.TryParseHtmlString(presetColorText,out var color)){RecordPreset();p.color=presetColorText;presetTransforms[p.id].GetComponent<Renderer>().sharedMaterial.color=color;}else presetStatus=global::Seaside.LocalizedText.Get("4de0aaa9ac3df61e");}y+=42;
  }
  if(GUI.Button(new Rect(0,y,233,32),global::Seaside.LocalizedText.Get("a1e18e1c749896d7")+(presetDraft.parts.Find(n=>n.id==p.parent)?.name??global::Seaside.LocalizedText.Get("5b8c57fab73c5ec5")),button))presetParentMenu=!presetParentMenu;y+=42;
  if(presetParentMenu){var parents=presetDraft.parts.Where(n=>n.primitive=="Group"&&!AssemblyProtocol.Descendant(presetDraft,n.id,p.id)).ToArray();
   if(GUI.Button(new Rect(0,y,233,30),global::Seaside.LocalizedText.Get("201a69afb0c8ea3d"),button))ReparentPresetPart(p,"");y+=36;
   foreach(var parent in parents){if(GUI.Button(new Rect(0,y,233,30),global::Seaside.LocalizedText.Get("8928b867f6c26c67")+parent.name,button))ReparentPresetPart(p,parent.id);y+=36;}
  }
  GUI.EndScrollView();
 }
 void ReparentPresetPart(AssemblyPart p,string parent){RecordPreset();p.parent=parent;var t=presetTransforms[p.id];t.SetParent(string.IsNullOrEmpty(parent)?presetRoot.transform:presetTransforms[parent],true);p.position=t.localPosition;p.rotation=t.localEulerAngles;p.scale=t.localScale;presetNumberDrafts.Clear();UpdatePresetPose(p);presetParentMenu=false;presetStatus=global::Seaside.LocalizedText.Get("1fdda0442745a6ce");}
}
}



