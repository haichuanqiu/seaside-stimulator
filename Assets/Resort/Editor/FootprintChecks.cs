using System;
using UnityEngine;
namespace Seaside {
public static class FootprintChecks {
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static float Area(SupportedWallFootprint marker){var mesh=marker.GetComponent<MeshFilter>().sharedMesh;var v=mesh.vertices;var t=mesh.GetTriangles(0);float area=0;for(int i=0;i<t.Length;i+=3)area+=Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).magnitude/2;return area;}
 public static object Run(){
  var root=new GameObject("Supported footprint verification");root.transform.position=new Vector3(300,50,300);
  try{
   var floor=ResortGeometry.Part(root.transform,"Floating floor",new Vector3(0,-.06f,0),new Vector3(4,.12f,4),ResortGeometry.Mat("#A57850"));
   var go=new GameObject("Footprint test strip");go.transform.SetParent(root.transform,false);go.transform.localPosition=Vector3.up*.025f;
   var marker=go.AddComponent<SupportedWallFootprint>();marker.Initialize(6);marker.RefreshSupport(true);
   float supportedArea=Area(marker);Require(Mathf.Abs(supportedArea-.72f)<.005f,"Footprint extends past supporting floor");
   go.transform.localPosition=Vector3.up*2;marker.RefreshSupport(true);Require(!marker.HasSupport,"Footprint is floating above a lower storey");
   go.transform.localPosition=Vector3.up*.025f;floor.SetActive(false);marker.RefreshSupport(true);Require(!marker.HasSupport,"A hidden floor must not receive a footprint");floor.SetActive(true);
   var net=ResortGeometry.Create(3);net.transform.SetParent(root.transform,false);NegativeSpaceSystem.Refresh();marker.RefreshSupport(true);float holedArea=Area(marker);
   Require(holedArea<.03f,"Footprint bridges the net's negative-space hole");
   net.SetActive(false);NegativeSpaceSystem.Refresh();marker.RefreshSupport(true);Require(Mathf.Abs(Area(marker)-supportedArea)<.005f,"Footprint did not recover after restoring the floor");
   return new {floorClipped=true,noFloatingStrip=true,hiddenFloorExcluded=true,negativeSpaceRespected=true,restoration=true,supportedArea,holedArea};
  }finally{root.SetActive(false);UnityEngine.Object.Destroy(root);}
 }
}
}
