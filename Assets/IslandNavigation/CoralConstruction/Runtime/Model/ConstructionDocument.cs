using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;

namespace CoralConstruction.Core {
 // Validates the complete candidate before publishing it. Readers cannot mutate the document.
 public sealed class ConstructionDocument {
  Dictionary<string,ConstructionNode> nodes=new Dictionary<string,ConstructionNode>(StringComparer.Ordinal);
  public event Action Changed;
  public int Count=>nodes.Count;
  public bool TryGet(string id,out ConstructionNode node)=>nodes.TryGetValue(id ?? "",out node);
  public IReadOnlyList<ConstructionNode> All()=>new ReadOnlyCollection<ConstructionNode>(nodes.Values.OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray());
  public IReadOnlyList<ConstructionNode> ChildrenOf(string id)=>new ReadOnlyCollection<ConstructionNode>(nodes.Values.Where(x=>x.ParentId==id).OrderBy(x=>x.Id,StringComparer.Ordinal).ToArray());
  public IReadOnlyList<ConstructionNode> LevelsOf(string houseId)=>new ReadOnlyCollection<ConstructionNode>(nodes.Values.Where(x=>x.ParentId==houseId && x.Kind==NodeKind.Level).OrderBy(x=>x.Level==LevelKind.Outdoor?0:x.Level==LevelKind.Roof?2:1).ThenBy(x=>x.FloorNumber).ToArray());
  public void Add(ConstructionNode node){if(node==null)throw new ArgumentNullException(nameof(node));if(nodes.ContainsKey(node.Id))throw new InvalidOperationException("Duplicate ID: "+node.Id);var candidate=new Dictionary<string,ConstructionNode>(nodes,StringComparer.Ordinal){{node.Id,node}};Commit(candidate);}
  public void Update(ConstructionNode node){if(node==null)throw new ArgumentNullException(nameof(node));if(!nodes.TryGetValue(node.Id,out var old))throw new InvalidOperationException("Unknown ID: "+node.Id);if(node.Kind!=old.Kind || node.Level!=old.Level || node.FloorNumber!=old.FloorNumber)throw new InvalidOperationException("The node's structural type cannot be changed by Update.");var candidate=new Dictionary<string,ConstructionNode>(nodes,StringComparer.Ordinal){[node.Id]=node};Commit(candidate);}
  public void RemoveSubtree(string id){if(!nodes.ContainsKey(id))throw new InvalidOperationException("Unknown ID: "+id);var remove=new HashSet<string>(StringComparer.Ordinal){id};bool changed;do{changed=false;foreach(var node in nodes.Values)if(node.ParentId!=null && remove.Contains(node.ParentId) && remove.Add(node.Id))changed=true;}while(changed);var candidate=new Dictionary<string,ConstructionNode>(nodes,StringComparer.Ordinal);foreach(var key in remove)candidate.Remove(key);foreach(var node in candidate.Values.ToArray()){var updated=node;if(node.StartHouseId!=null && remove.Contains(node.StartHouseId))updated=updated.WithHouseAtEndpoint(true,null);if(node.EndHouseId!=null && remove.Contains(node.EndHouseId))updated=updated.WithHouseAtEndpoint(false,null);candidate[node.Id]=updated;}Commit(candidate);}
  // For loading or undo: accepts any order, validates once and commits atomically.
  public void ReplaceAll(IEnumerable<ConstructionNode> source){if(source==null)throw new ArgumentNullException(nameof(source));var candidate=new Dictionary<string,ConstructionNode>(StringComparer.Ordinal);foreach(var node in source){if(node==null || candidate.ContainsKey(node.Id))throw new InvalidOperationException("Null node or duplicate ID.");candidate.Add(node.Id,node);}Commit(candidate);}
  void Commit(Dictionary<string,ConstructionNode> candidate){Validate(candidate);nodes=candidate;Changed?.Invoke();}
  static void Validate(Dictionary<string,ConstructionNode> candidate){
   var levels=new HashSet<string>(StringComparer.Ordinal);
   foreach(var node in candidate.Values){
    if(node.Kind==NodeKind.Group && (!string.IsNullOrEmpty(node.AssetId) || node.LocalPosition.sqrMagnitude>.00000001f || Quaternion.Angle(node.LocalRotation,Quaternion.identity)>.001f || (node.LocalScale-Vector3.one).sqrMagnitude>.00000001f))throw new InvalidOperationException("Ordinary groups are labels and cannot store assets or transforms.");
    if(node.ParentId!=null && !candidate.ContainsKey(node.ParentId))throw new InvalidOperationException("Missing parent: "+node.ParentId);
    foreach(var houseId in new[]{node.StartHouseId,node.EndHouseId})if(houseId!=null && (!candidate.TryGetValue(houseId,out var linkedHouse) || linkedHouse.Kind!=NodeKind.House))throw new InvalidOperationException("Path endpoint has no valid house: "+houseId);
    if(node.Kind==NodeKind.Level){if(node.ParentId==null || candidate[node.ParentId].Kind!=NodeKind.House)throw new InvalidOperationException("A level must belong directly to a house.");string key=node.ParentId+"\u001f"+node.Level+"\u001f"+node.FloorNumber;if(!levels.Add(key))throw new InvalidOperationException("The house already contains this level.");}
    var seen=new HashSet<string>(StringComparer.Ordinal);var current=node;while(current!=null){if(!seen.Add(current.Id))throw new InvalidOperationException("Hierarchy cycle.");current=current.ParentId==null?null:candidate[current.ParentId];}
   }
  }
 }
}
