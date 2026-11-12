using System;
using System.Collections.Generic;
using System.Linq;
using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Translates authoring definitions into independent scene nodes, without IO.
 public sealed class ConstructionItemPlacement {
  readonly ConstructionHistory history;readonly ConstructionCatalog catalog;readonly ConstructionGroupBehaviorRegistry groupBehaviors;
  public ConstructionItemPlacement(ConstructionDocument document,ConstructionHistory history,ConstructionCatalog catalog,ConstructionGroupBehaviorRegistry groupBehaviors=null){if(document==null)throw new ArgumentNullException(nameof(document));this.history=history??throw new ArgumentNullException(nameof(history));this.catalog=catalog?catalog:throw new ArgumentNullException(nameof(catalog));this.groupBehaviors=groupBehaviors??ConstructionGroupBehaviorRegistry.CreateDefault();if(!history.IsFor(document))throw new ArgumentException("History belongs to a different document.");}
  public string Place(ConstructionItem item,string parentId,Vector3 position,Quaternion rotation,Vector3 scale){
   var plan=Prepare(item,parentId,position,rotation,scale);history.Execute(new BatchNodesCommand(Array.Empty<ConstructionNode>(),plan.Nodes));return plan.RootId;
  }
  public ConstructionPlacementPlan Prepare(ConstructionItem item,string parentId,Vector3 position,Quaternion rotation,Vector3 scale){var nodes=new List<ConstructionNode>();string id=PlanItem(item,parentId,Matrix4x4.TRS(position,rotation,scale),nodes,new HashSet<ConstructionGroupTemplate>());return new ConstructionPlacementPlan(id,nodes);}
  internal string PlanItem(ConstructionItem item,string parentId,Matrix4x4 transform,List<ConstructionNode> nodes,HashSet<ConstructionGroupTemplate> stack){
   EnsureRegistered(item);string id=ConstructionNode.NewId();
   if(groupBehaviors.TryGet(item,out var behavior)){behavior.PlanPlacement(new ConstructionGroupPlacementContext(this,nodes,stack,id,parentId,item,transform));if(!nodes.Any(n=>n.Id==id && n.Kind==item.Kind))throw new InvalidOperationException("A group behavior must create its requested root node.");}
   else {ConstructionTransform.Decompose(transform,out var position,out var rotation,out var scale);nodes.Add(new ConstructionNode(id,parentId,item.Id,item.DisplayName,item.Kind,LevelKind.None,0,position,rotation,scale));}
   return id;
  }
  internal void ExpandTemplate(ConstructionGroupTemplate template,string groupId,Matrix4x4 baseMatrix,List<ConstructionNode> nodes,HashSet<ConstructionGroupTemplate> stack){
   if(!template || !stack.Add(template))throw new InvalidOperationException("Missing or recursive group template.");
   try {
    var parts=template.Parts;var ids=new HashSet<string>(StringComparer.Ordinal);foreach(var part in parts)if(part==null || string.IsNullOrEmpty(part.id) || !ids.Add(part.id))throw new InvalidOperationException("Invalid group part ID.");
    var visited=new HashSet<string>(StringComparer.Ordinal);
    void Walk(string parentPart,string targetGroup,Matrix4x4 matrix){
     foreach(var part in parts.Where(p=>(p.parentId??"")==parentPart)){
      if(!visited.Add(part.id))throw new InvalidOperationException("Cycle in group template.");var transform=matrix*Matrix4x4.TRS(part.position,part.rotation,part.scale);string id=ConstructionNode.NewId();
      if(!part.item){nodes.Add(Group(id,targetGroup,string.IsNullOrWhiteSpace(part.name)?"组合":part.name));Walk(part.id,id,transform);continue;}
      EnsureRegistered(part.item);if(parts.Any(p=>p.parentId==part.id))throw new InvalidOperationException("Item entries cannot contain template children.");
      PlanItem(part.item,targetGroup,transform,nodes,stack);
     }
    }
    Walk("",groupId,baseMatrix);if(visited.Count!=parts.Count)throw new InvalidOperationException("Group template has a missing parent or a cycle.");
   }finally{stack.Remove(template);}
  }
  void EnsureRegistered(ConstructionItem item){if(!item)throw new ArgumentNullException(nameof(item));item.Validate();if(!catalog.TryGetItem(item.Id,out var registered) || registered!=item)throw new InvalidOperationException("Item is not in the active catalog: "+item.DisplayName);}
  static ConstructionNode Group(string id,string parent,string name)=>new ConstructionNode(id,parent,"",name,NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one);
 }
}
