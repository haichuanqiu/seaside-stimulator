using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[Serializable] public class Storey {public int id;public float height;}
[Serializable] public class FloorOverride {public string key;public int storey;public bool removed;}
[Serializable] public sealed class RoomPlanLoosePoint {public int storey;public Vector2 position;}
[Serializable] public sealed class BuildingData {
 public const int RoofStoreyId=-1;
 public int baseStorey=1;
 public List<Storey> storeys=new List<Storey>();
 public List<RoomBlock> roomBlocks=new List<RoomBlock>();
 public List<RoomPlanLoosePoint> roomPlanLoosePoints=new List<RoomPlanLoosePoint>();
 public List<InteriorWallData> partitions=new List<InteriorWallData>();
 public List<WindowOpening> openings=new List<WindowOpening>();
 public List<FloorOverride> floorOverrides=new List<FloorOverride>();
 public List<StoreyStructure> structures=new List<StoreyStructure>();
 public Vector3 baseFloorOffset,roofLayerOffset;
 public void Normalize(){
  storeys=storeys??new List<Storey>();roomBlocks=roomBlocks??new List<RoomBlock>();roomPlanLoosePoints=roomPlanLoosePoints??new List<RoomPlanLoosePoint>();partitions=partitions??new List<InteriorWallData>();openings=openings??new List<WindowOpening>();floorOverrides=floorOverrides??new List<FloorOverride>();structures=structures??new List<StoreyStructure>();
 }
 public void EnsureStoreys(float worldScale){
  Normalize();if(storeys.Count==0)storeys.Add(new Storey{id=1,height=.26f});if(baseStorey==0)baseStorey=storeys[0].id;
  foreach(var block in roomBlocks){if(string.IsNullOrEmpty(block.uid))block.uid=Guid.NewGuid().ToString("N");if(block.storey==0)block.storey=ResolveStorey(block.origin.y,worldScale);}
 }
 public int ResolveStorey(float localHeight,float worldScale){
  Normalize();float best=float.MaxValue;int id=0;worldScale=Mathf.Abs(worldScale);
  foreach(var block in roomBlocks)if(block.storey!=0&&block.storey!=RoofStoreyId){float distance=Mathf.Abs(block.origin.y-localHeight)*worldScale;if(distance<best){best=distance;id=block.storey;}}
  if(id!=0&&best<=1.5001f)return id;
  foreach(var level in storeys){float distance=Mathf.Abs(level.height-localHeight)*worldScale;if(distance<best){best=distance;id=level.id;}}
  if(id!=0&&best<=1.5001f)return id;int next=1;foreach(var level in storeys)next=Mathf.Max(next,level.id+1);storeys.Add(new Storey{id=next,height=localHeight});return next;
 }
 public int ClosestStorey(float height){Normalize();float best=float.MaxValue;int id=baseStorey;foreach(var level in storeys){float distance=Mathf.Abs(level.height-height);if(distance<best){best=distance;id=level.id;}}return id;}
 public List<Storey> OrderedStoreys(){Normalize();var result=new List<Storey>(storeys);result.RemoveAll(level=>level.id==RoofStoreyId);result.Sort((a,b)=>a.height.CompareTo(b.height));return result;}
 public float RoofHeight(){
  float top=.26f;foreach(var level in OrderedStoreys()){float levelTop=level.height;bool hasRoom=false;foreach(var block in roomBlocks)if(block.storey==level.id||Mathf.Abs(block.origin.y-level.height)<.03f){levelTop=Mathf.Max(levelTop,block.Max.y);hasRoom=true;}if(!hasRoom)levelTop=level.height+3.3f;top=Mathf.Max(top,levelTop);}
  foreach(var block in roomBlocks)top=Mathf.Max(top,block.Max.y);return top+roofLayerOffset.y;
 }
}
}
