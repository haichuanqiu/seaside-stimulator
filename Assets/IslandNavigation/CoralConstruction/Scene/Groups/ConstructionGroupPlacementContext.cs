using System;
using System.Collections.Generic;
using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Short-lived draft passed to a behavior; it contains no scene objects or save service.
 public sealed class ConstructionGroupPlacementContext {
  readonly ConstructionItemPlacement planner;
  readonly List<ConstructionNode> nodes;
  readonly HashSet<ConstructionGroupTemplate> templateStack;
  public string Id { get; }
  public string ParentId { get; }
  public ConstructionItem Item { get; }
  public Matrix4x4 Transform { get; }
  internal ConstructionGroupPlacementContext(ConstructionItemPlacement planner,List<ConstructionNode> nodes,HashSet<ConstructionGroupTemplate> stack,string id,string parentId,ConstructionItem item,Matrix4x4 transform){this.planner=planner;this.nodes=nodes;templateStack=stack;Id=id;ParentId=parentId;Item=item;Transform=transform;}
  public void AddNode(ConstructionNode node){if(node==null)throw new ArgumentNullException(nameof(node));nodes.Add(node);}
  public void AddGroupLabel(string id,string parentId,string name)=>AddNode(new ConstructionNode(id,parentId,"",name,NodeKind.Group,LevelKind.None,0,Vector3.zero,Quaternion.identity,Vector3.one));
  public void AddItemNode(){ConstructionTransform.Decompose(Transform,out var position,out var rotation,out var scale);AddNode(new ConstructionNode(Id,ParentId,Item.Id,Item.DisplayName,Item.Kind,LevelKind.None,0,position,rotation,scale));}
  public void ExpandTemplate(ConstructionGroupTemplate template,string parentId,Matrix4x4 transform)=>planner.ExpandTemplate(template,parentId,transform,nodes,templateStack);
  public string PlaceChild(ConstructionItem item,string parentId,Matrix4x4 transform)=>planner.PlanItem(item,parentId,transform,nodes,templateStack);
 }
}
