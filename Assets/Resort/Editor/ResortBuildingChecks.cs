using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class ResortBuildingChecks {
 static RoomBlock B(float x,float y,float z,float w=6,float h=3.3f,float d=6)=>new RoomBlock{origin=new Vector3(x,y,z),size=new Vector3(w,h,d)};
 public static object Run(){
  var cases=new Dictionary<string,List<RoomBlock>>{
   {"horizontal overlap",new List<RoomBlock>{B(0,.26f,0),B(3,.26f,0)}},
   {"stacked full overlap",new List<RoomBlock>{B(0,.26f,0),B(0,3.56f,0)}},
   {"partial upper floor",new List<RoomBlock>{B(0,.26f,0),B(3,3.56f,0,4,3.3f,4)}},
   {"three-axis overlap",new List<RoomBlock>{B(0,.26f,0),B(2,1.76f,2),B(-2,3.56f,0)}},
   {"suspended room",new List<RoomBlock>{B(0,.26f,0),B(0,10.16f,0,4,3.3f,4)}}
  };
  int checkedFaces=0;var results=new List<object>();
  foreach(var pair in cases){
   var go=new GameObject("Union verification");var building=go.AddComponent<ResortBuilding>();building.Initialize(pair.Value,new List<WindowOpening>());
   foreach(var face in go.GetComponentsInChildren<BuildingSurface>()){
    Vector3 p=face.transform.localPosition;if(face.axis==1)p.y=face.top;
    bool roomFloor=face.axis==1&&face.sign<0&&ResortBuilding.RoomFloorAt(pair.Value,p);
    if(!building.Contains(p-face.normal*.01f)||!roomFloor&&building.Contains(p+face.normal*.01f))throw new Exception(pair.Key+": internal or inverted boundary");checkedFaces++;
   }
   if(pair.Key=="stacked full overlap"){bool floor=false;foreach(var face in go.GetComponentsInChildren<BuildingSurface>())if(face.axis==1&&Mathf.Abs(face.top-3.56f)<.01f){if(face.sign>0)throw new Exception("Duplicate ceiling between stacked rooms");floor=true;}if(!floor)throw new Exception("Upper room is missing its built-in floor");}
   if(pair.Key=="partial upper floor"){
    bool exposedRoof=false;foreach(var face in go.GetComponentsInChildren<BuildingSurface>())if(face.axis==1&&face.sign>0&&Mathf.Abs(face.top-3.56f)<.01f)exposedRoof=true;
    if(!exposedRoof)throw new Exception("Uncovered lower roof was removed");
    var cameraObject=new GameObject("Cutaway verification camera");var camera=cameraObject.AddComponent<Camera>();camera.transform.position=new Vector3(-10,12,-10);
    building.SetCutaway(true,0,camera,false);
    int hiddenUpperWalls=0,retainedUpperWalls=0,upperRoofs=0;
    foreach(var face in go.GetComponentsInChildren<BuildingSurface>(true)){
     if(face.axis!=1&&face.bottom>=3.55f){if(face.gameObject.activeSelf)retainedUpperWalls++;else hiddenUpperWalls++;}
     if(face.axis==1&&face.sign>0&&face.top>3.6f){upperRoofs++;if(face.gameObject.activeSelf)throw new Exception("Upper roof masks upper-room contents");}
     if(face.axis==1&&face.sign>0&&Mathf.Abs(face.top-3.56f)<.01f&&face.gameObject.activeSelf)throw new Exception("Ground-floor ceiling should be cut away");
    }
    if(hiddenUpperWalls==0||retainedUpperWalls==0||upperRoofs==0)throw new Exception("Upper rooms must retain back walls and remove front walls/roof");    building.SetCutaway(true,1,camera,false);
    foreach(var face in go.GetComponentsInChildren<BuildingSurface>(true))if(face.axis==1&&face.sign>0&&Mathf.Abs(face.top-6.86f)<.01f&&face.gameObject.activeSelf)throw new Exception("Selected upper-floor ceiling should be cut away");
    building.SetCutaway(false,0,camera,false);
    foreach(var face in go.GetComponentsInChildren<BuildingSurface>(true))if(!face.gameObject.activeSelf)throw new Exception("Exterior restoration left a surface hidden");
    UnityEngine.Object.Destroy(cameraObject);
   }
   if(pair.Key=="suspended room"){
    if(building.Contains(new Vector3(0,7,0)))throw new Exception("Unsupported gap was filled");
    var cameraObject=new GameObject("Floor occlusion camera");var camera=cameraObject.AddComponent<Camera>();camera.transform.position=new Vector3(0,16,0);
    building.SetCutaway(true,0,camera,false);
    foreach(var face in go.GetComponentsInChildren<BuildingSurface>(true))if(face.axis==1&&face.sign<0&&face.top>10&&face.gameObject.activeSelf)throw new Exception("Obstructing upper floor was not hidden");
    camera.transform.position=new Vector3(20,16,0);building.SetCutaway(true,0,camera,false);
    foreach(var face in go.GetComponentsInChildren<BuildingSurface>(true))if(face.axis==1&&face.sign<0&&face.top>10&&!face.gameObject.activeSelf)throw new Exception("Non-obstructing upper floor should remain");
    UnityEngine.Object.Destroy(cameraObject);
   }
   results.Add(new {scenario=pair.Key,faces=building.FaceCount,passed=true});UnityEngine.Object.Destroy(go);
  }
  return new {results,checkedFaces};
 }
}
}

