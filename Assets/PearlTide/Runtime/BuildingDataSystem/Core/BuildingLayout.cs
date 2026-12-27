using UnityEngine.Scripting;
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using PearlTide.Simulation;

namespace PearlTide.Model.Buildings
{
    [Serializable] public sealed class NodeTransform
    {
        public Vector3 position;
        public float yaw;
        public float scale=1;
        public NodeTransform Copy()=>new NodeTransform{position=position,yaw=yaw,scale=scale};
    }
    [JsonConverter(typeof(BuildingNodeConverter))]
    public abstract class BuildingNode : IBuildingLink
    {
        string IBuildingLink.Id => id;
        string IBuildingLink.ParentId => parentId;
        public string id,parentId;
        public virtual bool CanAlignWith(BuildingNode other) => other.parentId == parentId;
        public virtual float? ChildPlacementHeading => null;
        public abstract string Type {get;}
        public virtual string AssetId => null;
        public bool HasPart<T>() where T : class => this is ItemNode item && item.Has<T>();
        public abstract BuildingNode Copy();
    }
    public abstract class SpatialNode:BuildingNode { public NodeTransform transform=new NodeTransform(); }
    public class GroupNode:BuildingNode
    {
        public const string Kind = "group";
        public virtual void RotateHeading(float delta) { }
        public string presetId;
        public string[] shortcutTags = Array.Empty<string>();
        public override string Type => GroupNode.Kind;
        public override BuildingNode Copy()=>new GroupNode{id=id,parentId=parentId,presetId=presetId,shortcutTags=shortcutTags.ToArray()};
    }
    public sealed class BuildingDocument
    {
        public const int CurrentVersion = 2;
        internal const int MaxNodes = 2000;
        const int MaxDepth = BuildingHierarchy<BuildingNode>.MaxDepth;
        public int version = CurrentVersion;
        public string documentId=Guid.NewGuid().ToString("N");
        public List<BuildingNode> nodes=new List<BuildingNode>();
        // Only committed documents are indexed. Transaction candidates remain freely editable.
        BuildingHierarchy<BuildingNode> hierarchy;
        Dictionary<string,int> slots;
        Dictionary<string,HashSet<string>> users;

        // A caller may reuse this lookup for the duration of a synchronous read only.
        public IReadOnlyDictionary<string, BuildingNode> ReadNodeIndex() =>
            hierarchy?.Nodes ?? nodes.ToDictionary(node => node.id);

        public void IndexCommitted()
        {
            hierarchy = new BuildingHierarchy<BuildingNode>(nodes);
            IndexReferences();
        }

        void IndexReferences()
        {
            slots = new();
            users = new();
            for (int i = 0; i < nodes.Count; i++)
            {
                slots.Add(nodes[i].id, i);
                IndexReferences(nodes[i]);
            }
        }
        static IEnumerable<string> References(BuildingNode node) =>
            SpecialNodeCodecs.Find(node.Type)?.References(node) ?? Array.Empty<string>();
        void IndexReferences(BuildingNode node)
        {
            foreach (var target in References(node))
            {
                if (string.IsNullOrEmpty(target)) continue;
                if (!users.TryGetValue(target,out var set)) users[target] = set = new();
                set.Add(node.id);
            }
        }
        public HashSet<string> SubtreeIds(string root)
        {
            Require(root);
            return DescendantIds(new[] { root });
        }

        // Include roots even when an edit already removed the owning node.
        // Never retain an index across mutations of a transaction candidate.
        internal HashSet<string> DescendantIds(IEnumerable<string> roots) =>
            (hierarchy ?? new BuildingHierarchy<BuildingNode>(nodes)).DescendantIds(roots);

        public void RemoveSubtrees(IEnumerable<string> roots) => RemoveNodes(DescendantIds(roots));

        public IEnumerable<string> ReferencingNodes(string target) =>
            users.TryGetValue(target,out var found) ? found : Enumerable.Empty<string>();

        public bool IsIndependentLeaf(string id) => hierarchy?.Find(id) != null &&
            !hierarchy.HasChildren(id) && !users.ContainsKey(id);
        // Mutate a private save replica; callers own the supplied copy of the node.
        public void ApplySavedItem(ItemNode item,bool insert)
        {
            if (hierarchy == null) IndexCommitted();
            if (insert) InsertItem(item);
            else RemoveItem((ItemNode)Require(item.id));
        }
        internal void InsertItem(BuildingNode item)
        {
            // Packed storage: IDs are stable, array positions are deliberately unordered.
            slots.Add(item.id,nodes.Count);
            nodes.Add(item);
            hierarchy.Add(item);
            IndexReferences(item);
        }
        internal void RemoveItem(BuildingNode item)
        {
            int slot=slots[item.id];
            int last=nodes.Count-1;
            if (slot!=last)
            {
                var moved=nodes[last];
                nodes[slot]=moved;
                slots[moved.id]=slot;
            }
            nodes.RemoveAt(last);
            slots.Remove(item.id);
            hierarchy.Remove(item);
            foreach (var target in References(item))
                if (!string.IsNullOrEmpty(target) && users.TryGetValue(target,out var set))
                {
                    set.Remove(item.id);
                    if (set.Count == 0) users.Remove(target);
                }
        }
        public BuildingNode Find(string id) => string.IsNullOrEmpty(id) ? null :
            hierarchy == null ? nodes.Find(n => n.id == id) : hierarchy.Find(id);
        public BuildingNode Require(string id) => Find(id) ?? throw new InvalidOperationException("找不到节点。");
        public IEnumerable<BuildingNode> Children(string parent) =>
            hierarchy?.Children(parent) ?? nodes.Where(n => (n.parentId ?? "") == (parent ?? ""));
        public BuildingDocument Copy()=>new BuildingDocument{version=version,documentId=documentId,nodes=nodes.Select(n=>n.Copy()).ToList()};
        public WorldPose World(string id)
        {
            var n=Require(id);if(n is SpatialNode item)return new WorldPose(item.transform.position,item.transform.yaw,item.transform.scale);
            return new WorldPose(Center(id),0,1);
        }
        public float? PlacementHeading(string parent)
        {
            for (var node = Find(parent); node != null; node = Find(node.parentId))
            {
                if (node.ChildPlacementHeading is float heading) return heading;
            }
            return null;
        }

        void RotateGroupHeadings(HashSet<string> ids, float delta)
        {
            if (delta == 0f) return;
            foreach (var node in nodes)
                if (node is GroupNode group && ids.Contains(group.id)) group.RotateHeading(delta);
        }

        public void RemoveNodes(ISet<string> removed)
        {
            foreach (var node in nodes)
                if (!removed.Contains(node.id)) SpecialNodeCodecs.Find(node.Type)?.DetachRemoved(node,removed);
            nodes.RemoveAll(node=>removed.Contains(node.id));
        }

        public void SetWorld(string id,WorldPose pose)
        {
            if (Require(id) is not SpatialNode item) throw new InvalidOperationException("节点没有空间变换。");
            if (SpecialNodeCodecs.Find(item.Type)?.MovesChildren(item) == true)
            {
                var origin = item.transform;
                float ratio = pose.Scale/origin.scale, delta = pose.Yaw-origin.yaw;
                var rotation = Quaternion.Euler(0,delta,0);
                var ids = SubtreeIds(id);
                RotateGroupHeadings(ids, delta);
                foreach (var node in nodes)
                {
                    if (node is not SpatialNode child || child.id == id || !ids.Contains(child.id)) continue;
                    child.transform.position = pose.Position + rotation*((child.transform.position-origin.position)*ratio);
                    child.transform.yaw = Mathf.Repeat(child.transform.yaw+delta,360);
                    child.transform.scale *= ratio;
                }
            }
            item.transform.position=pose.Position;
            item.transform.yaw=Mathf.Repeat(pose.Yaw,360);
            item.transform.scale=pose.Scale;
        }
        public bool IsInside(string id, string ancestor)
        {
            int depth = 0;
            for (var node = Find(id); node != null; node = Find(node.parentId))
            {
                if (++depth > MaxDepth) throw new InvalidOperationException("层级循环或过深。");
                if (node.id == ancestor) return true;
            }
            return false;
        }

        public IEnumerable<SpatialNode> ItemsIn(string group)
        {
            if (Find(group) == null) yield break;
            var ids = DescendantIds(new[] { group });
            // Preserve document order for placement and floating-point sums.
            foreach (var node in nodes)
                if (node is SpatialNode item && ids.Contains(item.id)) yield return item;
        }
        public Vector3 Center(string group) => CenterOf(ItemsIn(group).ToArray());
        static Vector3 CenterOf(SpatialNode[] items) => items.Length == 0 ? Vector3.zero :
            items.Aggregate(Vector3.zero, (sum,item) => sum + item.transform.position) / items.Length;
        public void TransformGroup(string id,Vector3 position,float yaw,float scale)
        {
            if(!(Require(id) is GroupNode))throw new InvalidOperationException("目标不是普通层级。");
            var ids = SubtreeIds(id);
            var items = nodes.OfType<SpatialNode>().Where(n => ids.Contains(n.id)).ToArray();if(items.Length==0)throw new InvalidOperationException("空层级没有中心点。");
            if(!Finite(scale)||scale<=0)throw new InvalidOperationException("缩放必须大于零。");var center=CenterOf(items);var rotation=Quaternion.Euler(0,yaw,0);
            foreach(var item in items){item.transform.position=position+rotation*((item.transform.position-center)*scale);item.transform.yaw=Mathf.Repeat(item.transform.yaw+yaw,360);item.transform.scale*=scale;}
            RotateGroupHeadings(ids,yaw);
        }
        static bool AcceptsChild(BuildingNode parent,BuildingNode child)=>
            parent != null && (SpecialNodeCodecs.Find(parent.Type)?.AcceptsChild(parent,child) ?? parent is GroupNode);
        static bool AcceptsReparentedChild(BuildingNode parent,BuildingNode child)=>
            parent != null && (SpecialNodeCodecs.Find(parent.Type)?.AcceptsReparentedChild(parent,child) ?? parent is GroupNode);
        public void Reparent(string id,string parent)
        {
            if(!string.IsNullOrEmpty(parent)&&!AcceptsReparentedChild(Require(parent),Require(id)))throw new InvalidOperationException("目标层级不能接收此节点。");
            if(SpecialNodeCodecs.Find(Require(id).Type)?.AllowsReparenting(Require(id))==false)throw new InvalidOperationException("此节点不能调整所属层级。");
            for(var p=Find(parent);p!=null;p=Find(p.parentId))if(p.id==id)throw new InvalidOperationException("层级不能包含自身。");
            Require(id).parentId=parent??"";
        }
        void ValidateNode(BuildingNode n, Func<string,bool> itemExists,bool checkSiblings=true)
        {
                if(n is SpatialNode spatial){var t=spatial.transform;if(t==null||!Finite(t.position.x)||!Finite(t.position.y)||!Finite(t.position.z)||!Finite(t.yaw)||!Finite(t.scale)||t.scale<.01f||t.scale>100)throw new InvalidOperationException("物品变换无效。");}
            var codec = SpecialNodeCodecs.Find(n.Type);
            if (checkSiblings) codec?.Validate(n,this,itemExists);
            else codec?.ValidateIndividual(n,this,itemExists);
        }

        internal void ValidateNewItem(ItemNode item, Func<string,bool> exists)
        {
            if (nodes.Count >= MaxNodes || string.IsNullOrWhiteSpace(item.id) || Find(item.id) != null)
                throw new InvalidOperationException("Invalid new item or island capacity reached.");
            ValidateNode(item, exists);
            if (item.transform.position.sqrMagnitude > 100000000)
                throw new InvalidOperationException("Position outside island bounds.");
            var parent = string.IsNullOrEmpty(item.parentId) ? null : Require(item.parentId);
            if (parent != null && !AcceptsChild(parent, item))
                throw new InvalidOperationException("Invalid placement parent.");
            int depth = 1;
            for (; parent != null; parent = Find(parent.parentId))
                if (++depth > MaxDepth) throw new InvalidOperationException("Placement hierarchy too deep.");
        }

        public void Validate(Func<string, bool> itemExists) => ValidateLayout(itemExists, false);

        internal void ValidateAndIndex(Func<string, bool> itemExists) => ValidateLayout(itemExists, true);

        void ValidateLayout(Func<string, bool> itemExists, bool commit)
        {
            if (version != CurrentVersion || string.IsNullOrWhiteSpace(documentId) || nodes == null || nodes.Count > MaxNodes)
                throw new InvalidOperationException("布局版本或结构无效。");

            var previous = hierarchy;
            hierarchy = new BuildingHierarchy<BuildingNode>(nodes);
            try
            {
                hierarchy.Validate(AcceptsChild);
                foreach (var node in nodes)
                {
                    ValidateNode(node, itemExists);
                    if (node is SpatialNode spatial && spatial.transform.position.sqrMagnitude > 100000000)
                        throw new InvalidOperationException("世界变换超出范围。");
                }
                AnchorReferenceValidation.Validate(this);
                if (commit)
                {
                    IndexReferences();
                    previous = hierarchy;
                }
            }
            finally { hierarchy = previous; }
        }

        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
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
        public IEnumerable<ItemNode> PlatformDescendants(string id)
        {
            foreach (var node in Children(id))
            {
                if (node is not ItemNode platform || !platform.Has<PlatformPart>()) continue;
                yield return platform;
                foreach (var descendant in PlatformDescendants(platform.id)) yield return descendant;
            }
        }

        public IEnumerable<ItemNode> PlatformChain(string id)
        {
            for (var node=Find(id); node is ItemNode platform && platform.Has<PlatformPart>(); node=Find(platform.parentId))
                yield return platform;
        }
    }
}
