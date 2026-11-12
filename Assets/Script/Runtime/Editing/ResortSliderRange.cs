using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 class SliderRange {public float center,span;}
 readonly Dictionary<string,SliderRange> sliderRanges=new Dictionary<string,SliderRange>();
 float FineSlider(Rect rect,float value,float minimum,float maximum,bool heightMarkers=false,List<SliderAnchor> anchors=null,string context=""){
  clickedSliderAnchor=null;sliderPositionChanged=false;
  string scope=selected!=null?selected.data.uid:"tool:"+tool;
  string key=scope+":"+context+":"+(selectedBlock!=null?selectedBlock.GetHashCode():0)+":"+rect.y+":"+minimum+":"+maximum;
  if(!sliderRanges.TryGetValue(key,out var range)){
   range=new SliderRange{center=(minimum+maximum)/2,span=maximum-minimum};sliderRanges[key]=range;
  }
  float minSpan=Mathf.Max(.0002f,(maximum-minimum)/65536f);
  var style=new GUIStyle(GUI.skin.button){font=font,fontSize=14,fixedWidth=0,fixedHeight=0};
  // Zoom changes only the slider viewport, never the edited value or undo history.
  if(GUI.Button(new Rect(rect.x+rect.width-49,rect.y-3,23,23),new GUIContent("−",global::Seaside.LocalizedText.Get("35dae3993d4c253d")),style)){
   range.center=value;range.span=Mathf.Min(maximum-minimum,range.span*2);
  }
  if(GUI.Button(new Rect(rect.x+rect.width-23,rect.y-3,23,23),new GUIContent("＋",global::Seaside.LocalizedText.Get("67c93e587eee06de")),style)){
   range.center=value;range.span=Mathf.Max(minSpan,range.span/2);
  }
  if(value<range.center-range.span/2||value>range.center+range.span/2)range.center=value;
  float low=Mathf.Max(minimum,range.center-range.span/2),high=Mathf.Min(maximum,range.center+range.span/2);
  // Resolve marker input before the slider: their enlarged click regions overlap its track.
  var clickedMarker=anchors!=null?ReadSliderAnchorClick(key,rect,low,high,anchors):null;
  float result=GUI.HorizontalSlider(new Rect(rect.x,rect.y,rect.width-57,rect.height),value,low,high);
  sliderPositionChanged=Mathf.Abs(result-value)>.00000001f;
  if(clickedMarker!=null){result=clickedMarker.value;clickedSliderAnchor=clickedMarker;sliderPositionChanged=false;}
  var label=new GUIStyle(small??GUI.skin.label){font=font,fontSize=10,alignment=TextAnchor.MiddleLeft,wordWrap=false};
  float labelY=rect.y+(heightMarkers||anchors!=null?35:20);
  GUI.Label(new Rect(rect.x,labelY,(rect.width-57)/2,12),low.ToString("0.###"),label);
  label.alignment=TextAnchor.MiddleRight;
  GUI.Label(new Rect(rect.x+(rect.width-57)/2,labelY,(rect.width-57)/2,12),high.ToString("0.###"),label);
  if(heightMarkers)result=DrawHeightMarkers(rect,result,low,high);
  if(anchors!=null){
   var marker=new GUIStyle(GUI.skin.label){font=font,fontSize=22,alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(.15f,.65f,1)}};
   anchors.Sort((a,b)=>a.nearest.CompareTo(b.nearest));foreach(var anchor in anchors){if(anchor.value<low||anchor.value>high)continue;float px=Mathf.Lerp(rect.x+5,rect.x+rect.width-62,Mathf.InverseLerp(low,high,anchor.value));var old=GUI.color;var anchorColor=anchor.nearest?NearestAnchorColor:new Color(.15f,.65f,1);marker.normal.textColor=anchorColor;GUI.color=anchorColor;GUI.DrawTexture(new Rect(px-1,rect.y-2,2,12),Texture2D.whiteTexture);GUI.color=old;GUI.Label(new Rect(px-14,rect.y+8,28,26),new GUIContent("▲",anchor.label+" · "+anchor.value.ToString("F3")+global::Seaside.LocalizedText.Get("d2ec078bde36587c")),marker);}
  }
  return Mathf.Clamp(result,minimum,maximum);
 }
}
}
