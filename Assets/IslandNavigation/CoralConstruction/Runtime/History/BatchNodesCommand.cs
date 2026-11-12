using System;
using System.Collections.Generic;
using System.Linq;

namespace CoralConstruction.Core {
 // Commands operate on complete node values so one group placement is one undo step.
 public sealed class BatchNodesCommand : IConstructionCommand {
  readonly ConstructionNode[] before,after;
  public BatchNodesCommand(IEnumerable<ConstructionNode> before,IEnumerable<ConstructionNode> after){this.before=(before??throw new ArgumentNullException(nameof(before))).ToArray();this.after=(after??throw new ArgumentNullException(nameof(after))).ToArray();}
  public void Apply(ConstructionDocument document)=>Replace(document,before,after);
  public void Revert(ConstructionDocument document)=>Replace(document,after,before);
  static void Replace(ConstructionDocument document,ConstructionNode[] expected,ConstructionNode[] replacement){
   var ids=new HashSet<string>(expected.Select(n=>n.Id),StringComparer.Ordinal);if(ids.Count!=expected.Length)throw new InvalidOperationException("Duplicate node ID.");
   foreach(var node in expected)if(!document.TryGet(node.Id,out var current) || !ReferenceEquals(node,current))throw new InvalidOperationException("A node changed outside this history.");
   foreach(var node in replacement)if(!ids.Contains(node.Id) && document.TryGet(node.Id,out _))throw new InvalidOperationException("Node ID already exists.");
   document.ReplaceAll(document.All().Where(n=>!ids.Contains(n.Id)).Concat(replacement));
  }
 }
}
