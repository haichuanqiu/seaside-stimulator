using System;
using System.Linq;
using System.Globalization;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 readonly System.Collections.Generic.Dictionary<string,string> presetNumberDrafts=new System.Collections.Generic.Dictionary<string,string>();
 void DrawPlayerPresetLibrary(float width,float height){
  float w=820,h=Mathf.Min(730,height-50),x=(width-w)/2,y=(height-h)/2;Panel(new Rect(x,y,w,h));GUI.BeginGroup(new Rect(x+20,y+15,w-40,h-30));
  GUI.Label(new Rect(0,0,500,35),"我的预设 · 素体工坊",title);if(GUI.Button(new Rect(690,0,90,34),"关闭",button))presetLibrary=false;
  if(GUI.Button(new Rect(0,50,180,36),"新建预设",button))OpenPresetWorkshop();
  if(presetDraft!=null&&GUI.Button(new Rect(190,50,180,36),"继续上次草稿",button)){var draft=AssemblyProtocol.Copy(presetDraft);var saved=presetSavedState;OpenPresetWorkshop(draft);presetSavedState=saved;}
  if(selected?.data.assembly!=null&&GUI.Button(new Rect(380,50,220,36),"编辑选中物品的副本",button))OpenPresetWorkshop(selected.data.assembly);
  GUI.Label(new Rect(0,100,780,45),PlayerPresets.Error??"保存在本机；进入区或楼层后可放入场景，成为独立副本。选择“编辑”可修改、保存或另存。",small);
  var list=PlayerPresets.Presets.ToArray();float available=h-220;presetLibraryScroll=GUI.BeginScrollView(new Rect(0,150,780,available),presetLibraryScroll,new Rect(0,0,755,Mathf.Max(available,list.Length*64)));
  for(int i=0;i<list.Length;i++){var p=list[i];float row=i*64;GUI.Label(new Rect(0,row,390,48),p.name+"\n"+p.parts.Count+" 个节点",small);if(GUI.Button(new Rect(410,row,150,36),"编辑",button))OpenPresetWorkshop(p);if(GUI.Button(new Rect(575,row,160,36),"放入场景",button))ChoosePlayerPreset(p);}GUI.EndScrollView();
  if(list.Length==0)GUI.Label(new Rect(0,155,700,70),"还没有保存的预设。点击“新建预设”，从素体搭建或让 AI 生成。",small);GUI.EndGroup();
 }
 void DrawPresetWorkshop(float width,float height){
  DrawPresetGizmos();Panel(new Rect(0,0,width,88));
  GUI.Label(new Rect(24,14,340,35),"预设工坊"+(PresetDirty?" · 未保存":""),title);
  GUI.Label(new Rect(25,53,650,25),"右键环绕 · WASD 平移 · 滚轮缩放 · R 旋转 · Ctrl+Z 撤销 · Delete 删除",small);
  if(GUI.Button(new Rect(width-550,24,90,36),"撤销",button))UndoPreset();
  if(GUI.Button(new Rect(width-450,24,100,36),"聚焦作品",button))FramePreset();
  if(GUI.Button(new Rect(width-340,24,100,36),"保存预设",button))SavePresetDraft(false);
  if(GUI.Button(new Rect(width-230,24,100,36),"另存副本",button))SavePresetDraft(true);
  if(GUI.Button(new Rect(width-120,24,100,36),"返回场景",button)){ClosePresetWorkshop();return;}
  Panel(new Rect(12,100,250,height-154));Panel(new Rect(width-278,100,266,height-154));
  GUI.Label(new Rect(27,110,220,24),"预设名称",small);GUI.SetNextControlName("preset-name");string name=GUI.TextField(new Rect(26,139,220,30),presetDraft.name,60);if(name!=presetDraft.name){BeginPresetGesture();presetDraft.name=name;}
  GUI.Label(new Rect(27,180,220,24),"新增素体 / 分组",small);for(int i=0;i<7;i++)if(GUI.Button(new Rect(26+i%2*112,209+i/2*39,106,34),AssemblyProtocol.Labels[i],button))AddPresetPart(AssemblyProtocol.Types[i]);
  GUI.Label(new Rect(27,377,220,24),"部件层级 · "+presetDraft.parts.Count+" / 128",small);
  var rows=PresetTreeRows();float listH=height-570;presetListScroll=GUI.BeginScrollView(new Rect(26,407,225,listH),presetListScroll,new Rect(0,0,204,Mathf.Max(listH,rows.Length*38)));
  for(int i=0;i<rows.Length;i++){var p=rows[i];int depth=0;for(var parent=presetDraft.parts.Find(n=>n.id==p.parent);parent!=null;parent=presetDraft.parts.Find(n=>n.id==parent.parent))depth++;var old=GUI.backgroundColor;if(p.id==presetPartId)GUI.backgroundColor=new Color(.25f,.65f,.58f);if(GUI.Button(new Rect(0,i*38,201,33),new string(' ',Mathf.Min(depth,8)*2)+(p.primitive=="Group"?"▸ ":"")+p.name,button))SelectPresetPart(p.id);GUI.backgroundColor=old;}GUI.EndScrollView();
  GUI.Label(new Rect(27,height-150,220,85),"单击画面或列表选择部件\n分组的变换会带动其下级\n尺寸为局部缩放，单位米\n平面默认 10×10，圆柱高 2",small);
  presetSnap=GUI.Toggle(new Rect(width-270,60,250,24),presetSnap,"  半米网格吸附（拖动位置）");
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
  var p=PresetPart;if(p==null){GUI.Label(new Rect(x,116,230,90),"添加或选择一个素体。\nAI 生成的作品也可逐个编辑。",small);return;}
  float available=height-180;presetInspectorScroll=GUI.BeginScrollView(new Rect(x,115,250,available),presetInspectorScroll,new Rect(0,0,233,presetParentMenu?1200+presetDraft.parts.Count*36:1120));float y=0;
  GUI.Label(new Rect(0,y,233,25),p.primitive=="Group"?"分组":"素体 · "+p.primitive,small);y+=30;GUI.SetNextControlName("preset-part-name");string name=GUI.TextField(new Rect(0,y,233,28),p.name,60);if(name!=p.name){BeginPresetGesture();p.name=name;presetTransforms[p.id].name=name;}y+=40;
  if(GUI.Button(new Rect(0,y,112,34),"复制",button))DuplicatePresetPart();if(GUI.Button(new Rect(120,y,112,34),"删除及下级",button))DeletePresetPart();y+=44;
  if(GUI.Button(new Rect(0,y,233,34),presetDragMode?"完成编辑位置":"编辑位置 · 拖动中心 / 角点",button)){presetDragMode=!presetDragMode;EndPresetDrag();}y+=45;
  GUI.Label(new Rect(0,y,233,24),"局部位置",small);y+=27;var pos=p.position;var rot=p.rotation;var size=p.scale;
  for(int i=0;i<3;i++)pos[i]=PresetNumber(0,ref y,"XYZ"[i]+" 位置",pos[i],-100,100,"pos"+i);
  GUI.Label(new Rect(0,y,233,24),"局部旋转 · 度",small);y+=27;for(int i=0;i<3;i++)rot[i]=PresetNumber(0,ref y,"XYZ"[i]+" 旋转",rot[i],-180,360,"rot"+i);
  GUI.Label(new Rect(0,y,233,24),"局部缩放 · 各轴独立",small);y+=27;for(int i=0;i<3;i++)size[i]=PresetNumber(0,ref y,"XYZ"[i]+" 缩放",size[i],.02f,100,"scale"+i);
  if(pos!=p.position||rot!=p.rotation||size!=p.scale){BeginPresetGesture();p.position=pos;p.rotation=rot;p.scale=size;UpdatePresetPose(p);}
  if(p.primitive!="Group"){
   GUI.Label(new Rect(0,y,100,25),"颜色 #RRGGBB",small);presetColorText=GUI.TextField(new Rect(105,y,128,26),presetColorText??p.color,7);y+=35;
   if(GUI.Button(new Rect(0,y,233,32),"应用颜色",button)){if(presetColorText.Length==7&&ColorUtility.TryParseHtmlString(presetColorText,out var color)){RecordPreset();p.color=presetColorText;presetTransforms[p.id].GetComponent<Renderer>().sharedMaterial.color=color;}else presetStatus="颜色格式应为 #RRGGBB，例如 #43B8AC。";}y+=42;
  }
  if(GUI.Button(new Rect(0,y,233,32),"所属："+(presetDraft.parts.Find(n=>n.id==p.parent)?.name??"预设根节点"),button))presetParentMenu=!presetParentMenu;y+=42;
  if(presetParentMenu){var parents=presetDraft.parts.Where(n=>n.primitive=="Group"&&!AssemblyProtocol.Descendant(presetDraft,n.id,p.id)).ToArray();
   if(GUI.Button(new Rect(0,y,233,30),"移到预设根节点",button))ReparentPresetPart(p,"");y+=36;
   foreach(var parent in parents){if(GUI.Button(new Rect(0,y,233,30),"移入 "+parent.name,button))ReparentPresetPart(p,parent.id);y+=36;}
  }
  GUI.EndScrollView();
 }
 void ReparentPresetPart(AssemblyPart p,string parent){RecordPreset();p.parent=parent;var t=presetTransforms[p.id];t.SetParent(string.IsNullOrEmpty(parent)?presetRoot.transform:presetTransforms[parent],true);p.position=t.localPosition;p.rotation=t.localEulerAngles;p.scale=t.localScale;presetNumberDrafts.Clear();UpdatePresetPose(p);presetParentMenu=false;presetStatus="已调整所属，保持画面中的位置与尺寸。";}
}
}



