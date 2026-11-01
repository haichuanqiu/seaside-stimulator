using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class NegativeSpaceChecks {
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static bool Hit(CuttableSolid solid,Vector3 at,bool reverse=false){
  var dir=solid.transform.TransformDirection(NegativeSpaceSource.Direction(solid.axis));var point=solid.transform.TransformPoint(at);
  var ray=new Ray(point+(reverse?-dir:dir)*10,reverse?dir:-dir);
  foreach(var c in solid.GetComponents<Collider>())if(c.enabled&&c.Raycast(ray,out _,20))return true;return false;
 }
 static NegativeSpaceSource Source(Transform parent,CutAxis axis=CutAxis.Y){
  var go=new GameObject("Test negative space");go.transform.SetParent(parent,false);var s=go.AddComponent<NegativeSpaceSource>();s.axis=axis;s.contactDepth=.2f;
  s.contours.Add(new CutContour{points=new List<Vector2>{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)}});return s;
 }
 static void Refresh(){NegativeSpaceSystem.Refresh();Physics.SyncTransforms();}
 public static object Run(){
  var root=new GameObject("Negative space checks");root.transform.position=new Vector3(200,100,200);var results=new List<string>();
  try{
   var slab=ResortGeometry.Part(root.transform,"Floating floor",Vector3.zero,new Vector3(6,.8f,6),ResortGeometry.Mat("#A57850"));var solid=slab.GetComponent<CuttableSolid>();
   var net=Source(root.transform);net.transform.localPosition=new Vector3(0,.35f,0);net.transform.localRotation=Quaternion.Euler(0,37,0);Refresh();
   Check(solid.HasCut&&!Hit(solid,Vector3.zero)&&!Hit(solid,Vector3.zero,true),"Rotated cut must pass through both sides of thick floor");Check(Hit(solid,new Vector3(.45f,0,.45f)),"Uncut material was removed");results.Add("rotated thick slab, complete penetration from both sides");
   net.transform.localPosition=Vector3.up*2;Refresh();Check(!solid.HasCut&&Hit(solid,Vector3.zero),"Height change must restore a non-overlapping floor");results.Add("height-based contact and restoration");
   net.transform.localPosition=Vector3.zero;net.transform.localRotation=Quaternion.identity;var other=Source(root.transform);other.transform.localPosition=new Vector3(.6f,0,0);Refresh();Check(!Hit(solid,Vector3.zero),"Overlapping cutters must union rather than cancel");net.enabled=false;Refresh();Check(!Hit(solid,Vector3.zero),"Removing one cutter must preserve the other");other.enabled=false;Refresh();Check(Hit(solid,Vector3.zero),"Removing every cutter must restore the original collider");results.Add("multiple overlapping sources and deletion restoration");
   net.enabled=true;net.contours[0].points=new List<Vector2>{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,0),new Vector2(0,0),new Vector2(0,1),new Vector2(-1,1)};Refresh();Check(!Hit(solid,new Vector3(-.5f/6,0,.5f/6))&&Hit(solid,new Vector3(.5f/6,0,.5f/6)),"Concave contour must preserve its notch");results.Add("concave non-rectangular profile");
   net.contours[0].points=new List<Vector2>{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)};net.contours.Add(new CutContour{points=new List<Vector2>{new Vector2(-.3f,-.3f),new Vector2(.3f,-.3f),new Vector2(.3f,.3f),new Vector2(-.3f,.3f)}});Refresh();Check(Hit(solid,Vector3.zero)&&!Hit(solid,new Vector3(.7f/6,0,0)),"Profile holes must retain material islands");results.Add("profile with internal island");
   net.gameObject.AddComponent<PlacementPreview>();Refresh();Check(!solid.HasCut,"Placement previews must not alter geometry");results.Add("preview excluded");
   var horizontal=Source(root.transform,CutAxis.Z);var wall=ResortGeometry.Part(root.transform,"Wall panel",new Vector3(0,0,5),new Vector3(6,4,.6f),ResortGeometry.Mat("#F8EDD5"));horizontal.transform.localPosition=new Vector3(0,0,5);Refresh();var wallSolid=wall.GetComponent<CuttableSolid>();Check(wallSolid.HasCut&&!Hit(wallSolid,Vector3.zero)&&!Hit(wallSolid,Vector3.zero,true),"Horizontal source should pierce entire wall");horizontal.axis=CutAxis.Y;Refresh();Check(!wallSolid.HasCut,"Vertical source must not become a horizontal cutter");results.Add("single-axis restriction and horizontal extension");horizontal.enabled=false;
   var cover=Source(root.transform);cover.transform.localScale=Vector3.one*10;Refresh();Check(solid.HasCut&&!Hit(solid,Vector3.zero)&&!Hit(solid,new Vector3(.45f,0,.45f)),"A fully covered slab must have no residual collider");results.Add("full slab removal");
   return new {passed=results.Count,results};
  }finally{root.SetActive(false);UnityEngine.Object.Destroy(root);}
 }
}
}
