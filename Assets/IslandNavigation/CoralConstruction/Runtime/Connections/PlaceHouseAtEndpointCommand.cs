using System;
using System.Linq;
using System.Collections.Generic;

namespace CoralConstruction.Core {
 // One atomic edit, independent of serialization, file IO and rendering.
 public sealed class PlaceHouseAtEndpointCommand : IConstructionCommand {
  readonly ConstructionNode pathBefore,pathAfter,house; readonly ConstructionNode[] added;
  public string HouseId=>house.Id;
  public PlaceHouseAtEndpointCommand(ConstructionNode path,bool start,ConstructionNode house):this(path,start,house?.Id,new[]{house}){}
  public PlaceHouseAtEndpointCommand(ConstructionNode path,bool start,string houseId,IEnumerable<ConstructionNode> nodes){
   pathBefore=path ?? throw new ArgumentNullException(nameof(path));if(nodes==null)throw new ArgumentNullException(nameof(nodes));added=nodes.ToArray();if(added.Any(n=>n==null))throw new ArgumentException("Placement contains a null node.");var map=new Dictionary<string,ConstructionNode>(StringComparer.Ordinal);foreach(var n in added){if(map.ContainsKey(n.Id))throw new ArgumentException("Duplicate placement node.");map.Add(n.Id,n);}if(string.IsNullOrEmpty(houseId) || !map.TryGetValue(houseId,out house))throw new ArgumentException("Placement has no house root.");
   if(path.Kind!=NodeKind.Path || house.Kind!=NodeKind.House)throw new ArgumentException("Expected a path and a house.");
   foreach(var node in added){if(node==house)continue;var current=node;var seen=new HashSet<string>(StringComparer.Ordinal);while(current!=house){if(!seen.Add(current.Id) || current.ParentId==null || !map.TryGetValue(current.ParentId,out current))throw new ArgumentException("Placement nodes must belong to the house.");}}
   if(!string.IsNullOrEmpty(start?path.StartHouseId:path.EndHouseId))throw new InvalidOperationException("Endpoint already connected.");
   pathAfter=path.WithHouseAtEndpoint(start,house.Id);
  }
  public void Apply(ConstructionDocument document){Require(document,pathBefore);foreach(var node in added)if(document.TryGet(node.Id,out _))throw new InvalidOperationException("Placement ID is already used.");document.ReplaceAll(document.All().Where(n=>n.Id!=pathBefore.Id).Concat(new[]{pathAfter}).Concat(added));}
  public void Revert(ConstructionDocument document){Require(document,pathAfter);var ids=new HashSet<string>(added.Select(n=>n.Id),StringComparer.Ordinal);foreach(var node in added)if(!document.TryGet(node.Id,out var current) || !ReferenceEquals(current,node) || document.ChildrenOf(node.Id).Any(child=>!ids.Contains(child.Id)))throw new InvalidOperationException("The new house changed outside this history.");document.ReplaceAll(document.All().Where(n=>n.Id!=pathAfter.Id && !ids.Contains(n.Id)).Concat(new[]{pathBefore}));}
  static void Require(ConstructionDocument doc,ConstructionNode expected){if(!doc.TryGet(expected.Id,out var node) || !ReferenceEquals(node,expected))throw new InvalidOperationException("Path changed before the operation completed.");}
 }
}
