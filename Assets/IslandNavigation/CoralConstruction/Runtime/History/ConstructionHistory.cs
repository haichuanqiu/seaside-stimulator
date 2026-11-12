using System;
using System.Collections.Generic;
using System.Linq;

namespace CoralConstruction.Core {
 public interface IConstructionCommand {
  void Apply(ConstructionDocument document);
  void Revert(ConstructionDocument document);
 }
 // One history per open document; no scene objects or UI state are retained.
 public sealed class ConstructionHistory {
  readonly ConstructionDocument document;
  readonly int limit;
  readonly List<IConstructionCommand> undo=new List<IConstructionCommand>(),redo=new List<IConstructionCommand>();
  public bool CanUndo=>undo.Count>0;
  public bool CanRedo=>redo.Count>0;
  public bool IsFor(ConstructionDocument value)=>ReferenceEquals(document,value);
  public ConstructionHistory(ConstructionDocument document,int limit=100){this.document=document ?? throw new ArgumentNullException(nameof(document));if(limit<1)throw new ArgumentOutOfRangeException(nameof(limit));this.limit=limit;}
  public void Execute(IConstructionCommand command){if(command==null)throw new ArgumentNullException(nameof(command));command.Apply(document);undo.Add(command);if(undo.Count>limit)undo.RemoveAt(0);redo.Clear();}
  public void Undo(){if(!CanUndo)return;var i=undo.Count-1;var command=undo[i];command.Revert(document);undo.RemoveAt(i);redo.Add(command);}
  public void Redo(){if(!CanRedo)return;var i=redo.Count-1;var command=redo[i];command.Apply(document);redo.RemoveAt(i);undo.Add(command);}
  public void Clear(){undo.Clear();redo.Clear();}
 }
 public sealed class AddNodeCommand : IConstructionCommand {
  readonly ConstructionNode node;
  public AddNodeCommand(ConstructionNode node){this.node=node ?? throw new ArgumentNullException(nameof(node));}
  public void Apply(ConstructionDocument document)=>document.Add(node);
  public void Revert(ConstructionDocument document){if(!document.TryGet(node.Id,out var current) || !ReferenceEquals(current,node) || document.ChildrenOf(node.Id).Count!=0)throw new InvalidOperationException("Added node changed outside this history.");document.RemoveSubtree(node.Id);}
 }
 public sealed class UpdateNodeCommand : IConstructionCommand {
  readonly ConstructionNode before,after;
  public UpdateNodeCommand(ConstructionNode before,ConstructionNode after){this.before=before ?? throw new ArgumentNullException(nameof(before));this.after=after ?? throw new ArgumentNullException(nameof(after));if(before.Id!=after.Id)throw new ArgumentException("Cannot change an instance ID.");}
  public void Apply(ConstructionDocument document){Require(document,before);document.Update(after);}
  public void Revert(ConstructionDocument document){Require(document,after);document.Update(before);}
  static void Require(ConstructionDocument document,ConstructionNode expected){if(!document.TryGet(expected.Id,out var actual) || !ReferenceEquals(actual,expected))throw new InvalidOperationException("Node was modified outside this history.");}
 }
 public sealed class RemoveSubtreeCommand : IConstructionCommand {
  readonly string id;List<ConstructionNode> removed,affectedPaths;
  public RemoveSubtreeCommand(string id){this.id=id ?? throw new ArgumentNullException(nameof(id));}
  public void Apply(ConstructionDocument document){if(!document.TryGet(id,out _))throw new InvalidOperationException("Unknown ID: "+id);var ids=new HashSet<string>(StringComparer.Ordinal){id};var all=document.All();bool found;do{found=false;foreach(var n in all)if(n.ParentId!=null && ids.Contains(n.ParentId) && ids.Add(n.Id))found=true;}while(found);removed=all.Where(n=>ids.Contains(n.Id)).ToList();affectedPaths=all.Where(n=>!ids.Contains(n.Id) && ((n.StartHouseId!=null && ids.Contains(n.StartHouseId)) || (n.EndHouseId!=null && ids.Contains(n.EndHouseId)))).ToList();document.RemoveSubtree(id);}
  public void Revert(ConstructionDocument document){if(removed==null)throw new InvalidOperationException("Command has not been applied.");var restored=new HashSet<string>(affectedPaths.Select(n=>n.Id),StringComparer.Ordinal);document.ReplaceAll(document.All().Where(n=>!restored.Contains(n.Id)).Concat(affectedPaths).Concat(removed));}
 }
}
