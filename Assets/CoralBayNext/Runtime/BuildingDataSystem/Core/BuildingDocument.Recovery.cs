using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace CoralBayNext.Model.Buildings
{
    public sealed partial class BuildingDocument
    {
        // Operates only on a detached, current-version document. No file or editor access.
        public int RecoverSavedNodes(Func<string,bool> exists,Func<BuildingDocument,BuildingNode,bool> canRestore)
        {
            if (version != CurrentVersion || hierarchy != null)
                throw new InvalidOperationException("Recovery requires a detached current-version document.");
            int original=nodes.Count;
            // Structural failures are removed first, so codecs and World never traverse a cycle.
            while(nodes.Count>0)
            {
                IndexCommitted();
                var bad=new HashSet<string>();
                foreach(var n in nodes)
                {
                    if(!string.IsNullOrEmpty(n.parentId) && !AcceptsChild(Find(n.parentId),n))bad.Add(n.id);
                    int depth = 0;
                    for (var p = n; p != null; p = Find(p.parentId))
                        if (++depth > MaxDepth) { bad.Add(n.id); break; }
                    if(References(n).Any(id=>!string.IsNullOrEmpty(id)&&Find(id)==null))bad.Add(n.id);
                    if(canRestore!=null)
                    {
                        try{if(!canRestore(this,n))bad.Add(n.id);}
                        catch(Exception ex) when(IsBadRecord(ex)){bad.Add(n.id);}
                    }
                }
                if(bad.Count==0)
                    foreach(var n in nodes)
                    {
                        try
                        {
                            ValidateNode(n,exists,checkSiblings:false);
                            if(n is SpatialNode spatial && spatial.transform.position.sqrMagnitude>100000000)bad.Add(n.id);
                        }
                        catch(Exception ex) when(IsBadRecord(ex)){bad.Add(n.id);}
                    }
                if (bad.Count == 0)
                    foreach (var node in nodes)
                        SpecialNodeCodecs.Find(node.Type)?.FindConflicts(this,node,slots,bad);
                if(bad.Count==0)bad.UnionWith(AnchorReferenceValidation.InvalidPaths(this));
                if(bad.Count==0 && nodes.Count>MaxNodes)bad.UnionWith(nodes.Skip(MaxNodes).Select(n=>n.id));
                if(bad.Count==0)break;
                nodes.RemoveAll(n=>bad.Contains(n.id));
            }
            Validate(exists);
            // A recovered document has the same mutable, unindexed contract as Decode.
            hierarchy=null;slots=null;users=null;
            return original-nodes.Count;
        }
        static bool IsBadRecord(Exception ex)=>ex is JsonException or ArgumentException or InvalidOperationException or
            InvalidCastException or FormatException or OverflowException or NullReferenceException or IndexOutOfRangeException;

    }
}
