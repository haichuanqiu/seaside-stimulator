using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    [Serializable] public sealed class NodeTransform
    {
        public Vector3 position;
        public float yaw;
        public float scale=1;
        public NodeTransform Copy()=>new NodeTransform{position=position,yaw=yaw,scale=scale};
    }
    [JsonConverter(typeof(BuildingNodeConverter))]
    public abstract class BuildingNode
    {
        public string id,parentId;
        public virtual bool CanAlignWith(BuildingNode other) => other.parentId == parentId;
        public virtual string DefaultLabel => Type;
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
        public override string DefaultLabel => "普通层级";
        public virtual void RotateHeading(float delta) { }
        public string presetId;
        public string[] shortcutTags = Array.Empty<string>();
        public override string Type => GroupNode.Kind;
        public override BuildingNode Copy()=>new GroupNode{id=id,parentId=parentId,presetId=presetId,shortcutTags=shortcutTags.ToArray()};
    }
    public sealed partial class BuildingDocument
    {
        public const int CurrentVersion = 2;
        public int version = CurrentVersion;
        public string documentId=Guid.NewGuid().ToString("N");
        public List<BuildingNode> nodes=new List<BuildingNode>();
        // Only committed documents are indexed. Transaction candidates remain freely editable.
        Dictionary<string,BuildingNode> byId;
        Dictionary<string,HashSet<BuildingNode>> children;
        Dictionary<string,int> slots;
        Dictionary<string,HashSet<string>> users;
        // A transaction is mutable, so these indexes exist only for the duration of validation.
        Dictionary<string,BuildingNode> validationById;
        Dictionary<string,List<BuildingNode>> validationChildren;
        public void IndexCommitted()
        {
            byId = new(); children = new(); users = new(); slots = new();
            for (int i=0;i<nodes.Count;i++) slots.Add(nodes[i].id,i);
            foreach (var node in nodes) IndexNode(node);
        }
        static IEnumerable<string> References(BuildingNode node) =>
            SpecialNodeCodecs.Find(node.Type)?.References(node) ?? Array.Empty<string>();
        void IndexNode(BuildingNode node)
        {
            byId.Add(node.id,node);
            string parent = node.parentId ?? "";
            if (!children.TryGetValue(parent,out var siblings)) children[parent] = siblings = new();
            siblings.Add(node);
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
            var result = new HashSet<string>();
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string id = pending.Pop();
                if (!result.Add(id)) continue;
                foreach (var child in Children(id)) pending.Push(child.id);
            }
            return result;
        }
        public IEnumerable<string> ReferencingNodes(string target) =>
            users.TryGetValue(target,out var found) ? found : Enumerable.Empty<string>();

        public bool IsIndependentLeaf(string id) => byId != null && byId.ContainsKey(id) &&
            !children.ContainsKey(id) && !users.ContainsKey(id);
        // Mutate a private save replica; callers own the supplied copy of the node.
        public void ApplySavedItem(ItemNode item,bool insert)
        {
            if (byId == null) IndexCommitted();
            if (insert) InsertItem(item);
            else RemoveItem((ItemNode)Require(item.id));
        }
        internal void InsertItem(BuildingNode item)
        {
            // Packed storage: IDs are stable, array positions are deliberately unordered.
            slots.Add(item.id,nodes.Count);
            nodes.Add(item);
            IndexNode(item);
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
            byId.Remove(item.id);
            var parent = item.parentId ?? "";
            var siblings = children[parent];
            siblings.Remove(item);
            if (siblings.Count == 0) children.Remove(parent);
            foreach (var target in References(item))
                if (!string.IsNullOrEmpty(target) && users.TryGetValue(target,out var set))
                {
                    set.Remove(item.id);
                    if (set.Count == 0) users.Remove(target);
                }
        }
        public BuildingNode Find(string id) => string.IsNullOrEmpty(id) ? null :
            validationById != null ? (validationById.TryGetValue(id,out var validated) ? validated : null) :
            byId == null ? nodes.Find(n=>n.id==id) : byId.TryGetValue(id,out var node) ? node : null;
        public BuildingNode Require(string id)=>Find(id)??throw new InvalidOperationException("找不到节点。");
        public IEnumerable<BuildingNode> Children(string parent)=> validationChildren != null ?
            (validationChildren.TryGetValue(parent ?? "",out var validated) ? validated : Enumerable.Empty<BuildingNode>()) :
            children == null ? nodes.Where(n=>(n.parentId??"")== (parent??"")) :
            children.TryGetValue(parent ?? "",out var siblings) ? siblings : Enumerable.Empty<BuildingNode>();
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

        void RotateGroupHeadings(string root, float delta)
        {
            if (delta == 0f) return;
            foreach (var group in nodes.OfType<GroupNode>())
                if (IsInside(group.id, root)) group.RotateHeading(delta);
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
                RotateGroupHeadings(id,delta);
                foreach (var child in ItemsIn(id))
                {
                    if (child.id==id) continue;
                    child.transform.position = pose.Position + rotation*((child.transform.position-origin.position)*ratio);
                    child.transform.yaw = Mathf.Repeat(child.transform.yaw+delta,360);
                    child.transform.scale *= ratio;
                }
            }
            item.transform.position=pose.Position;
            item.transform.yaw=Mathf.Repeat(pose.Yaw,360);
            item.transform.scale=pose.Scale;
        }
        public bool IsInside(string id,string ancestor){for(var n=Find(id);n!=null;n=Find(n.parentId))if(n.id==ancestor)return true;return false;}

        public IEnumerable<SpatialNode> ItemsIn(string group)=>nodes.OfType<SpatialNode>().Where(n=>IsInside(n.id,group));
        public Vector3 Center(string group){var items=ItemsIn(group).ToArray();return items.Length==0?Vector3.zero:items.Aggregate(Vector3.zero,(sum,item)=>sum+item.transform.position)/items.Length;}
        public void TransformGroup(string id,Vector3 position,float yaw,float scale)
        {
            if(!(Require(id) is GroupNode))throw new InvalidOperationException("目标不是普通层级。");var items=ItemsIn(id).ToArray();if(items.Length==0)throw new InvalidOperationException("空层级没有中心点。");
            if(!Finite(scale)||scale<=0)throw new InvalidOperationException("缩放必须大于零。");var center=Center(id);var rotation=Quaternion.Euler(0,yaw,0);
            foreach(var item in items){item.transform.position=position+rotation*((item.transform.position-center)*scale);item.transform.yaw=Mathf.Repeat(item.transform.yaw+yaw,360);item.transform.scale*=scale;}
            RotateGroupHeadings(id,yaw);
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
            if (nodes.Count >= 2000 || string.IsNullOrWhiteSpace(item.id) || Find(item.id) != null)
                throw new InvalidOperationException("Invalid new item or island capacity reached.");
            ValidateNode(item, exists);
            if (item.transform.position.sqrMagnitude > 100000000)
                throw new InvalidOperationException("Position outside island bounds.");
            var parent = string.IsNullOrEmpty(item.parentId) ? null : Require(item.parentId);
            if (parent != null && !AcceptsChild(parent, item))
                throw new InvalidOperationException("Invalid placement parent.");
            int depth = 1;
            for (; parent != null; parent = Find(parent.parentId))
                if (++depth > 64) throw new InvalidOperationException("Placement hierarchy too deep.");
        }

        public void Validate(Func<string,bool> itemExists)
        {
            if(version!=CurrentVersion||string.IsNullOrWhiteSpace(documentId)||nodes==null||nodes.Count>2000)throw new InvalidOperationException("布局版本或结构无效。");
            var ids=new Dictionary<string,BuildingNode>();var childIndex=new Dictionary<string,List<BuildingNode>>();foreach(var n in nodes)
            {
                if(n==null||string.IsNullOrWhiteSpace(n.id)||ids.ContainsKey(n.id))throw new InvalidOperationException("节点无效或 ID 重复。");
                ids.Add(n.id,n);
                var parent=n.parentId??"";
                if(!childIndex.TryGetValue(parent,out var siblings))childIndex[parent]=siblings=new List<BuildingNode>();
                siblings.Add(n);
            }
            var previousIds=validationById;var previousChildren=validationChildren;
            validationById=ids;validationChildren=childIndex;
            try
            {
                foreach(var n in nodes)ValidateNode(n,itemExists);
                foreach(var n in nodes){if(!string.IsNullOrEmpty(n.parentId)&&!AcceptsChild(Find(n.parentId),n))throw new InvalidOperationException("父层级无效。");var visited=new HashSet<string>();for(var p=n;p!=null;p=Find(p.parentId))if(!visited.Add(p.id)||visited.Count>64)throw new InvalidOperationException("层级循环或过深。");var pose=World(n.id);if(!Finite(pose.Scale)||pose.Scale<.001f||pose.Scale>1000||pose.Position.sqrMagnitude>100000000)throw new InvalidOperationException("世界变换超出范围。");}
                AnchorReferenceValidation.Validate(this);
            }
            finally {validationById=previousIds;validationChildren=previousChildren;}
        }
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
    }
}




