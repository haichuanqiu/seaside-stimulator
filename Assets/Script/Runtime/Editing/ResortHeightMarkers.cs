using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 float DrawHeightMarkers(Rect rect,float value,float low,float high){
  GameObject subject=selected!=null&&selectedBlock==null?selected.go:preview;
  if(!subject||high-low<.00001f)return value;
  // Mesh bounds provide the actual foot height; architectural pieces use their placement anchor.
  float offset=0;int kind=selected!=null?selected.data.kind:tool;
  if(!WalkGroundAnchored(kind)&&!(selected!=null?IsBuilding(selected.data):IsBuilding(kind))){
   float bottom=float.PositiveInfinity;
   foreach(var filter in subject.GetComponentsInChildren<MeshFilter>()){
    if(!filter.sharedMesh)continue;
    foreach(var v in filter.sharedMesh.vertices)bottom=Mathf.Min(bottom,filter.transform.TransformPoint(v).y);
   }
   if(!float.IsInfinity(bottom))offset=subject.transform.position.y-bottom;
  }
  var position=subject.transform.position;
  var hits=Physics.RaycastAll(new Vector3(position.x,high-offset+.1f,position.z),Vector3.down,high-low+.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
  Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  var targets=new List<float>();
  var markerStyle=new GUIStyle(GUI.skin.label){font=font,fontSize=22,alignment=TextAnchor.MiddleCenter,normal={textColor=new Color(.15f,.65f,1)}};
  foreach(var hit in hits){
   if(hit.normal.y<.6f||hit.transform.IsChildOf(subject.transform)||hit.transform.GetComponentInParent<PlacementPreview>())continue;
   var renderer=hit.transform.GetComponent<Renderer>();if(renderer&&!renderer.enabled)continue;
   float targetHeight=hit.point.y+offset;if(targetHeight<low||targetHeight>high)continue;
   if(targets.Exists(t=>Mathf.Abs(t-targetHeight)<.015f))continue;
   targets.Add(targetHeight);
   // Match the slider's thumb travel, including its end padding.
   float x=Mathf.Lerp(rect.x+5,rect.x+rect.width-62,Mathf.InverseLerp(low,high,targetHeight));
   var old=GUI.color;GUI.color=new Color(.15f,.65f,1);GUI.DrawTexture(new Rect(x-1,rect.y-2,2,12),Texture2D.whiteTexture);GUI.color=old;
   if(GUI.Button(new Rect(x-14,rect.y+8,28,26),new GUIContent("▲",global::Seaside.LocalizedText.Get("f6df59be4065789c")+targetHeight.ToString("F3")+global::Seaside.LocalizedText.Get("601304d670810e05")),markerStyle)){
    value=targetHeight;message=global::Seaside.LocalizedText.Get("00d409d171df96a2")+targetHeight.ToString("F3")+" m";
   }
  }
  return value;
 }
}
}
