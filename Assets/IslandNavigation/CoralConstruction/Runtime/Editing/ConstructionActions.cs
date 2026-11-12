using System;
using UnityEngine;
using System.Collections.Generic;

namespace CoralConstruction.Core {
 // Programmatic edit operations. Pointer input and camera raycasts belong to the UI layer.
 public sealed class ConstructionActions {
  readonly ConstructionDocument document;readonly ConstructionHistory history;
  public ConstructionActions(ConstructionDocument document,ConstructionHistory history){this.document=document ?? throw new ArgumentNullException(nameof(document));this.history=history ?? throw new ArgumentNullException(nameof(history));if(!history.IsFor(document))throw new ArgumentException("History belongs to a different document.",nameof(history));}
  public void Transform(string id,Vector3 localPosition,Quaternion localRotation,Vector3 localScale){var before=Get(id);history.Execute(new UpdateNodeCommand(before,before.WithTransform(localPosition,localRotation,localScale)));}
  public void Rename(string id,string name){var before=Get(id);history.Execute(new UpdateNodeCommand(before,before.WithName(name)));}
  public void Reparent(string id,string parentId,Vector3 localPosition,Quaternion localRotation,Vector3 localScale){var before=Get(id);history.Execute(new UpdateNodeCommand(before,before.WithParent(parentId,localPosition,localRotation,localScale)));}
  public void Delete(string id)=>history.Execute(new RemoveSubtreeCommand(id));
  // Group labels have no transform. Apply a parent-space delta to their first
  // non-group descendants; each special subtree then moves as a unit.
  public void TransformGroup(string id,Matrix4x4 delta){
   var group=Get(id);if(group.Kind!=NodeKind.Group)throw new InvalidOperationException("Not an ordinary group.");
   var before=new List<ConstructionNode>();var after=new List<ConstructionNode>();CollectGroupTransforms(id,delta,before,after);
   if(before.Count>0)history.Execute(new BatchNodesCommand(before,after));
  }
  // The caller supplies the old-parent-to-new-parent transform to preserve world placement.
  public void ReparentGroup(string id,string newParent,Matrix4x4 oldToNewParent){
   var group=Get(id);if(group.Kind!=NodeKind.Group)throw new InvalidOperationException("Not an ordinary group.");
   var before=new List<ConstructionNode>{group};var after=new List<ConstructionNode>{group.WithParent(newParent,Vector3.zero,Quaternion.identity,Vector3.one)};CollectGroupTransforms(id,oldToNewParent,before,after);
   history.Execute(new BatchNodesCommand(before,after));
  }
  void CollectGroupTransforms(string id,Matrix4x4 delta,List<ConstructionNode> before,List<ConstructionNode> after){var pending=new Stack<string>();pending.Push(id);while(pending.Count>0)foreach(var child in document.ChildrenOf(pending.Pop())){if(child.Kind==NodeKind.Group){pending.Push(child.Id);continue;}var matrix=delta*Matrix4x4.TRS(child.LocalPosition,child.LocalRotation,child.LocalScale);ConstructionTransform.Decompose(matrix,out var position,out var rotation,out var scale);before.Add(child);after.Add(child.WithTransform(position,rotation,scale));}}
  ConstructionNode Get(string id){if(!document.TryGet(id,out var node))throw new InvalidOperationException("Unknown ID: "+id);return node;}
 }
}
