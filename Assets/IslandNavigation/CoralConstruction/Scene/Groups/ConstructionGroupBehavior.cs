using System;
using System.Collections.Generic;
using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Presentation data only: the scene UI decides how to render each view ID.
 public sealed class ConstructionGroupDisplay {
  public ConstructionNode Group { get; }
  public bool ShowInTree { get; }
  public string TreeName { get; }
  public bool CanEnter { get; }
  public string DetailViewId { get; }
  public string DetailTitle { get; }
  public IReadOnlyList<ConstructionNode> Children { get; }
  // Optional runtime data for a specialized detail view; it is not scene/save data.
  public object DetailData { get; }
  public ConstructionGroupDisplay(ConstructionNode group,bool showInTree,string treeName,bool canEnter,string detailViewId,string detailTitle,IReadOnlyList<ConstructionNode> children,object detailData=null){
   if(canEnter && string.IsNullOrWhiteSpace(detailViewId))throw new ArgumentException("An enterable group needs a detail view ID.");
   Group=group??throw new ArgumentNullException(nameof(group));ShowInTree=showInTree;TreeName=treeName;CanEnter=canEnter;DetailViewId=detailViewId;DetailTitle=detailTitle;Children=children??Array.Empty<ConstructionNode>();DetailData=detailData;
  }
 }
 public interface IConstructionGroupBehavior {
  // Use the current node, not a shared template: ordinary groups have no source.
  ConstructionGroupDisplay Describe(ConstructionDocument document,ConstructionNode group);
  // Append a proposed placement; it commits atomically only when all handlers succeed.
  void PlanPlacement(ConstructionGroupPlacementContext context);
 }
 public sealed class ConstructionGroupBehaviorRegistry {
  readonly Dictionary<NodeKind,IConstructionGroupBehavior> behaviors=new Dictionary<NodeKind,IConstructionGroupBehavior>();
  readonly Dictionary<string,IConstructionGroupBehavior> itemBehaviors=new Dictionary<string,IConstructionGroupBehavior>(StringComparer.Ordinal);
  public static ConstructionGroupBehaviorRegistry CreateDefault(){var registry=new ConstructionGroupBehaviorRegistry();registry.Register(NodeKind.Group,new OrdinaryGroupBehavior());registry.Register(NodeKind.House,new HouseGroupBehavior());registry.Register(NodeKind.Path,new PathGroupBehavior());return registry;}
  public void Register(NodeKind kind,IConstructionGroupBehavior behavior){if(kind!=NodeKind.Group && kind!=NodeKind.House && kind!=NodeKind.Path)throw new ArgumentException("This node type is not a group.",nameof(kind));behaviors[kind]=behavior??throw new ArgumentNullException(nameof(behavior));}
  // Special items retain their asset IDs, allowing a particular house/path to override its kind.
  public void RegisterItem(string itemId,IConstructionGroupBehavior behavior){if(string.IsNullOrWhiteSpace(itemId))throw new ArgumentException("Item ID is required.",nameof(itemId));itemBehaviors[itemId]=behavior??throw new ArgumentNullException(nameof(behavior));}
  public bool TryGet(NodeKind kind,out IConstructionGroupBehavior behavior)=>behaviors.TryGetValue(kind,out behavior);
  public bool TryGet(ConstructionNode node,out IConstructionGroupBehavior behavior){behavior=null;return node!=null && ((IsSpecial(node.Kind) && TryGetItem(node.AssetId,out behavior)) || TryGet(node.Kind,out behavior));}
  public bool TryGet(ConstructionItem item,out IConstructionGroupBehavior behavior){behavior=null;return item && ((IsSpecial(item.Kind) && TryGetItem(item.Id,out behavior)) || TryGet(item.Kind,out behavior));}
  static bool IsSpecial(NodeKind kind)=>kind==NodeKind.House || kind==NodeKind.Path;
  bool TryGetItem(string itemId,out IConstructionGroupBehavior behavior){behavior=null;return !string.IsNullOrEmpty(itemId) && itemBehaviors.TryGetValue(itemId,out behavior);}
  public ConstructionGroupDisplay Describe(ConstructionDocument document,ConstructionNode node){if(document==null)throw new ArgumentNullException(nameof(document));if(node==null)throw new ArgumentNullException(nameof(node));if(!TryGet(node,out var behavior))throw new InvalidOperationException("No group behavior for "+node.Kind);return behavior.Describe(document,node)??throw new InvalidOperationException("A group must provide display information.");}
 }
 // Implementations can inherit the defaults and override only what differs.
 public abstract class ConstructionGroupBehavior : IConstructionGroupBehavior {
  protected virtual string DetailViewId=>"group";
  public virtual ConstructionGroupDisplay Describe(ConstructionDocument document,ConstructionNode group)=>new ConstructionGroupDisplay(group,true,group.Name,true,DetailViewId,group.Name,document.ChildrenOf(group.Id));
  public abstract void PlanPlacement(ConstructionGroupPlacementContext context);
 }
 public sealed class OrdinaryGroupBehavior : ConstructionGroupBehavior {
  public override void PlanPlacement(ConstructionGroupPlacementContext context){context.AddGroupLabel(context.Id,context.ParentId,context.Item.DisplayName);context.ExpandTemplate(context.Item.GroupTemplate,context.Id,context.Transform);}
 }
 // These defaults can be replaced by a registered implementation without changing the editor.
 public class HouseGroupBehavior : ConstructionGroupBehavior {
  protected override string DetailViewId=>"house";
  public override void PlanPlacement(ConstructionGroupPlacementContext context)=>context.AddItemNode();
 }
 public class PathGroupBehavior : ConstructionGroupBehavior {
  protected override string DetailViewId=>"path";
  public override void PlanPlacement(ConstructionGroupPlacementContext context)=>context.AddItemNode();
 }
}
