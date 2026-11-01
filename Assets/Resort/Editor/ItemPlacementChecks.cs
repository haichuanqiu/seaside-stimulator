using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace Seaside {
public static class ItemPlacementChecks {
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 static double Volume(Mesh mesh){double v=0;var p=mesh.vertices;var t=mesh.triangles;for(int i=0;i<t.Length;i+=3)v+=Vector3.Dot(p[t[i]],Vector3.Cross(p[t[i+1]],p[t[i+2]]))/6.0;return Math.Abs(v);}
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static string Run(){
  var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);var original=cube.GetComponent<MeshFilter>().sharedMesh;var rooms=new List<RoomBlock>{new RoomBlock{origin=new Vector3(.25f,-1,0),size=new Vector3(1,2,2)}};
  var inside=RoomVolumeClip.Cut(original,Matrix4x4.identity,rooms,true);var outside=RoomVolumeClip.Cut(original,Matrix4x4.identity,rooms,false);
  Check(Math.Abs(Volume(inside)-.75)<.001,"interior closed volume");Check(Math.Abs(Volume(outside)-.25)<.001,"exterior closed volume");
  var distantHouse=new GameObject("Clip test distant owner");distantHouse.transform.position=Vector3.right*50;var neighbor=new GameObject("Clip test neighboring house");var clip=cube.AddComponent<RoomClippedItem>();clip.Refresh(distantHouse.transform,rooms,false,new List<RoomClipRegion>{new RoomClipRegion{house=neighbor.transform,rooms=rooms}});Check(Math.Abs(Volume(cube.GetComponent<MeshFilter>().sharedMesh)-.25)<.001,"exterior clips neighboring rooms as well");UnityEngine.Object.Destroy(distantHouse);UnityEngine.Object.Destroy(neighbor);
  rooms.Add(new RoomBlock{origin=new Vector3(-.25f,-1,0),size=new Vector3(1,2,2)});var union=RoomVolumeClip.Cut(original,Matrix4x4.identity,rooms,true);Check(Math.Abs(Volume(union)-1)<.001,"overlapping room union without duplicates");
  var empty=RoomVolumeClip.Cut(original,Matrix4x4.identity,rooms,false);Check(empty.vertexCount==0,"complete exterior removal");
  var rotated=RoomVolumeClip.Cut(original,Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(0,37,0),Vector3.one),rooms,true);Check(Volume(rotated)>.8&&Volume(rotated)<=1.001,"rotated clipping");
  foreach(var mesh in new[]{inside,outside,union,empty,rotated})UnityEngine.Object.Destroy(mesh);UnityEngine.Object.Destroy(cube);
  var editor=UnityEngine.Object.FindFirstObjectByType<ResortEditor>();var type=typeof(ResortEditor);var snapshot=(string)type.GetMethod("Snapshot",Flags).Invoke(editor,null);
  try{
   type.GetMethod("Add",Flags).Invoke(editor,new object[]{7,new Vector3(100,5,100),0f,1f,null,null,null});var objects=(IList)type.GetField("objects",Flags).GetValue(editor);var table=objects[objects.Count-1];var tableGo=(GameObject)table.GetType().GetField("go").GetValue(table);
   type.GetMethod("Add",Flags).Invoke(editor,new object[]{11,new Vector3(100,8,100),0f,1f,null,null,null});var plant=objects[objects.Count-1];var plantGo=(GameObject)plant.GetType().GetField("go").GetValue(plant);type.GetField("selected",Flags).SetValue(editor,plant);Physics.SyncTransforms();
   Check((bool)type.GetMethod("SnapSelectedDown",Flags).Invoke(editor,null),"snap success");Check(Math.Abs(plantGo.transform.position.y-6.21f)<.005,"nearest tabletop rather than floor");
   Check(plantGo.GetComponent<FloorMembership>().itemMember,"item storey membership");
   type.GetMethod("Add",Flags).Invoke(editor,new object[]{14,new Vector3(-11,1.36f,7),30f,1f,null,null,null});type.GetMethod("RefreshRoomClipping",Flags).Invoke(editor,null);NegativeSpaceSystem.Refresh();
   var floor=objects[objects.Count-1];var floorGo=(GameObject)floor.GetType().GetField("go").GetValue(floor);Check(floorGo.GetComponent<RoomClippedItem>()!=null,"indoor clipping integrated");
   var solid=floorGo.GetComponentInChildren<CuttableSolid>();Check(solid.GetComponent<MeshFilter>().sharedMesh.vertexCount>0,"indoor floor retained at room bottom");
   type.GetMethod("Add",Flags).Invoke(editor,new object[]{3,new Vector3(-11,1.36f,7),0f,1f,null,null,null});NegativeSpaceSystem.Refresh();Check(solid.HasCut,"net opening stacks with indoor clipping");
   int activeColliders=0;foreach(var collider in solid.GetComponents<Collider>())if(collider.enabled)activeColliders++;Check(activeColliders==1,"only cut collision remains active");
   var ownerId=plantGo.GetComponent<FloorMembership>().owner;object owner=null;foreach(var entry in objects){var data=(ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry);if(data.uid==ownerId){owner=entry;break;}}
   var ownerGo=(GameObject)owner.GetType().GetField("go").GetValue(owner);var ownerData=(ResortEditor.Item)owner.GetType().GetField("data").GetValue(owner);ownerData.storeys.Add(new Storey{id=99,height=10});var plantData=(ResortEditor.Item)plant.GetType().GetField("data").GetValue(plant);plantData.storey=99;type.GetMethod("InitializeFloors",Flags).Invoke(editor,new[]{plant});type.GetMethod("EnterRoom",Flags).Invoke(editor,new object[]{ownerGo});type.GetMethod("SelectStorey",Flags).Invoke(editor,new object[]{0});type.GetMethod("RefreshFloorVisuals",Flags).Invoke(editor,null);Check(!plantGo.GetComponentInChildren<Renderer>().enabled,"upper items hidden with storey");
  }finally{type.GetMethod("Restore",Flags).Invoke(editor,new object[]{snapshot});}
  return "PASS: closed interior/exterior, overlapping rooms, complete removal, rotation, tabletop snap, item storeys, indoor integration";
 }
}
}
