using System;
using System.Collections.Generic;
using System.Linq;
using CoralConstruction.Core;

namespace CoralConstruction.Scene {
 // A reusable draft: callers can combine placement with another atomic operation.
 public sealed class ConstructionPlacementPlan {
  public string RootId { get; }
  public IReadOnlyList<ConstructionNode> Nodes { get; }
  internal ConstructionPlacementPlan(string rootId,IEnumerable<ConstructionNode> nodes){RootId=rootId??throw new ArgumentNullException(nameof(rootId));Nodes=Array.AsReadOnly(nodes.ToArray());}
 }
}
