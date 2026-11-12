using System;
using UnityEngine;

namespace CoralConstruction.Core {
 public enum NodeKind { Group, House, Level, Object, Path }
 public enum LevelKind { None, Outdoor, Floor, Roof }

 // A value in the document, not a MonoBehaviour or a scene object.
 public sealed class ConstructionNode {
  public string Id { get; }
  public string ParentId { get; }
  public string AssetId { get; }
  public string Name { get; }
  public NodeKind Kind { get; }
  public LevelKind Level { get; }
  public int FloorNumber { get; }
  public Vector3 LocalPosition { get; }
  public Quaternion LocalRotation { get; }
  public Vector3 LocalScale { get; }
  public string StartHouseId { get; }
  public string EndHouseId { get; }

  public ConstructionNode(string id, string parentId, string assetId, string name, NodeKind kind,
   LevelKind level, int floorNumber, Vector3 localPosition, Quaternion localRotation, Vector3 localScale, string startHouseId=null, string endHouseId=null) {
   if(string.IsNullOrWhiteSpace(id))throw new ArgumentException("An instance ID is required.",nameof(id));
   if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("A name is required.",nameof(name));
   if(!Enum.IsDefined(typeof(NodeKind),kind) || !Enum.IsDefined(typeof(LevelKind),level))throw new ArgumentException("Unknown node or level type.");
   if(kind==NodeKind.Level ? level==LevelKind.None || (level==LevelKind.Floor ? floorNumber<1 : floorNumber!=0) : level!=LevelKind.None || floorNumber!=0)throw new ArgumentException("Invalid level information.");
   if(!Finite(localPosition.x)||!Finite(localPosition.y)||!Finite(localPosition.z)||!Finite(localScale.x)||!Finite(localScale.y)||!Finite(localScale.z)||localScale.x<=0||localScale.y<=0||localScale.z<=0)throw new ArgumentException("Position and positive scale must be finite.");
   if(!Finite(localRotation.x)||!Finite(localRotation.y)||!Finite(localRotation.z)||!Finite(localRotation.w) || Quaternion.Dot(localRotation,localRotation)<.000001f)throw new ArgumentException("Rotation must be a finite, nonzero quaternion.");
   Id=id;ParentId=string.IsNullOrEmpty(parentId)?null:parentId;AssetId=assetId ?? "";Name=name;Kind=kind;Level=level;FloorNumber=floorNumber;
   LocalPosition=localPosition;LocalRotation=Quaternion.Normalize(localRotation);LocalScale=localScale;
   if(kind!=NodeKind.Path && (!string.IsNullOrEmpty(startHouseId) || !string.IsNullOrEmpty(endHouseId)))throw new ArgumentException("Only a path has endpoints.");
   StartHouseId=string.IsNullOrEmpty(startHouseId)?null:startHouseId;EndHouseId=string.IsNullOrEmpty(endHouseId)?null:endHouseId;
  }
  static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
  public ConstructionNode WithParent(string parentId,Vector3 position,Quaternion rotation,Vector3 scale)=>new ConstructionNode(Id,parentId,AssetId,Name,Kind,Level,FloorNumber,position,rotation,scale,StartHouseId,EndHouseId);
  public ConstructionNode WithTransform(Vector3 position,Quaternion rotation,Vector3 scale)=>WithParent(ParentId,position,rotation,scale);
  public ConstructionNode WithName(string name)=>new ConstructionNode(Id,ParentId,AssetId,name,Kind,Level,FloorNumber,LocalPosition,LocalRotation,LocalScale,StartHouseId,EndHouseId);
  public ConstructionNode WithHouseAtEndpoint(bool start,string houseId)=>new ConstructionNode(Id,ParentId,AssetId,Name,Kind,Level,FloorNumber,LocalPosition,LocalRotation,LocalScale,start?houseId:StartHouseId,start?EndHouseId:houseId);
  public static string NewId()=>Guid.NewGuid().ToString("N");
 }
}
