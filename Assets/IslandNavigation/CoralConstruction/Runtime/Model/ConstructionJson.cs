using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralConstruction.Core {
 // This format is independent of scene objects and the previous building save format.
 public static class ConstructionJson {
  [Serializable] sealed class Envelope { public int version; public List<Row> nodes; public List<GroupRow> groups; }
  [Serializable] sealed class GroupRow { public string id,parentId,name; }
  [Serializable] sealed class Row { public string id,parentId,assetId,name,startHouseId,endHouseId;public NodeKind kind;public LevelKind level;public int floorNumber;public Vector3 position,scale;public Quaternion rotation; }
  public static string Write(ConstructionDocument document){if(document==null)throw new ArgumentNullException(nameof(document));var data=new Envelope{version=3,nodes=new List<Row>(),groups=new List<GroupRow>()};foreach(var n in document.All()){if(n.Kind==NodeKind.Group){data.groups.Add(new GroupRow{id=n.Id,parentId=n.ParentId,name=n.Name});continue;}data.nodes.Add(new Row{id=n.Id,parentId=n.ParentId,assetId=n.AssetId,name=n.Name,kind=n.Kind,level=n.Level,floorNumber=n.FloorNumber,position=n.LocalPosition,rotation=n.LocalRotation,scale=n.LocalScale,startHouseId=n.StartHouseId,endHouseId=n.EndHouseId});}return JsonUtility.ToJson(data,true);}
  public static ConstructionDocument Read(string json){if(string.IsNullOrWhiteSpace(json))throw new ArgumentException("Document is empty.");var data=JsonUtility.FromJson<Envelope>(json);if(data==null || data.version!=3 || data.nodes==null || data.groups==null)throw new InvalidOperationException("Unsupported or invalid construction document.");var nodes=new List<ConstructionNode>();foreach(var r in data.nodes){if(r==null || r.kind==NodeKind.Group)throw new InvalidOperationException("Invalid node.");nodes.Add(new ConstructionNode(r.id,r.parentId,r.assetId,r.name,r.kind,r.level,r.floorNumber,r.position,r.rotation,r.scale,r.startHouseId,r.endHouseId));}foreach(var g in data.groups){if(g==null)throw new InvalidOperationException("Invalid group.");nodes.Add(new ConstructionNode(g.id,g.parentId,"",g.name,NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one));}var result=new ConstructionDocument();result.ReplaceAll(nodes);return result;}
 }
}
