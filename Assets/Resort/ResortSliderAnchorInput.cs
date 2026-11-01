using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string pressedSliderAnchorOwner;SliderAnchor pressedSliderAnchor;Rect pressedSliderAnchorRect;int pressedSliderAnchorControl;
 void ClearSliderAnchorCapture(){
  if(pressedSliderAnchor!=null&&GUIUtility.hotControl==pressedSliderAnchorControl)GUIUtility.hotControl=0;
  pressedSliderAnchor=null;pressedSliderAnchorOwner=null;
 }
 SliderAnchor ReadSliderAnchorClick(string owner,Rect slider,float low,float high,List<SliderAnchor> anchors){
  int control=GUIUtility.GetControlID(17349283,FocusType.Passive);var ev=Event.current;if(ev==null)return null;
  if(pressedSliderAnchor!=null&&pressedSliderAnchorOwner==owner){
   if(ev.type==EventType.MouseDrag&&ev.button==0){ev.Use();return null;}
   if(ev.type==EventType.MouseUp&&ev.button==0){
    var result=pressedSliderAnchorRect.Contains(ev.mousePosition)?pressedSliderAnchor:null;
    if(GUIUtility.hotControl==pressedSliderAnchorControl)GUIUtility.hotControl=0;
    pressedSliderAnchor=null;pressedSliderAnchorOwner=null;ev.Use();return result;
   }
  }
  if(ev.type!=EventType.MouseDown||ev.button!=0||GUIUtility.hotControl!=0)return null;
  SliderAnchor chosen=null;Rect chosenRect=new Rect();float closest=float.PositiveInfinity;
  foreach(var anchor in anchors){
   if(anchor.value<low||anchor.value>high)continue;
   float px=Mathf.Lerp(slider.x+5,slider.x+slider.width-62,Mathf.InverseLerp(low,high,anchor.value));var hit=new Rect(px-14,slider.y+8,28,26);if(!hit.Contains(ev.mousePosition))continue;
   float distance=Mathf.Abs(ev.mousePosition.x-px);
   if(chosen==null||anchor.nearest&&!chosen.nearest||anchor.nearest==chosen.nearest&&distance<closest){chosen=anchor;chosenRect=hit;closest=distance;}
  }
  if(chosen!=null){
   // Capture the exact target and its purple/blue state on mouse-down, before any alignment.
   pressedSliderAnchor=new SliderAnchor(chosen.value,chosen.label,chosen.nearest,chosen.reference?.Copy());pressedSliderAnchorOwner=owner;pressedSliderAnchorRect=chosenRect;pressedSliderAnchorControl=control;GUIUtility.hotControl=control;ev.Use();
  }
  return null;
 }
}
}
