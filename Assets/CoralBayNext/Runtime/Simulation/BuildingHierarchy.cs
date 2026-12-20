using System;
using System.Collections.Generic;

namespace CoralBayNext.Simulation
{
    public interface IBuildingLink
    {
        string Id { get; }
        string ParentId { get; }
    }

    // A snapshot of ownership, independent of transforms, view objects and save formats.
    // After indexing, edits to a parent link require a fresh index.
    public sealed class BuildingHierarchy<T> where T : class, IBuildingLink
    {
        public const int MaxDepth = 64;
        readonly Dictionary<string, T> nodes = new();
        readonly Dictionary<string, HashSet<T>> children = new();
        public IReadOnlyDictionary<string, T> Nodes => nodes;

        public BuildingHierarchy(IEnumerable<T> items)
        {
            foreach (var item in items) Add(item);
        }

        public void Add(T item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Id) || !nodes.TryAdd(item.Id, item))
                throw new InvalidOperationException("节点无效或 ID 重复。");
            var parent = item.ParentId ?? "";
            if (!children.TryGetValue(parent, out var siblings))
                children.Add(parent, siblings = new HashSet<T>());
            siblings.Add(item);
        }

        public void Remove(T item)
        {
            if (Find(item.Id) != item) throw new InvalidOperationException("节点不在当前层级。");
            nodes.Remove(item.Id);
            var parent = item.ParentId ?? "";
            var siblings = children[parent];
            siblings.Remove(item);
            if (siblings.Count == 0) children.Remove(parent);
        }

        public T Find(string id) => id != null && nodes.TryGetValue(id, out var item) ? item : null;
        public bool HasChildren(string id) => children.ContainsKey(id ?? "");
        public IEnumerable<T> Children(string id) =>
            children.TryGetValue(id ?? "", out var siblings) ? siblings : Array.Empty<T>();

        public void Validate(Func<T, T, bool> acceptsChild)
        {
            // Cache complete paths only. A path longer than the depth limit also bounds cycles.
            var depths = new Dictionary<string, int>(nodes.Count);
            var path = new Stack<T>();
            foreach (var item in nodes.Values)
            {
                if (depths.ContainsKey(item.Id)) continue;
                int depth = 0;
                for (var node = item; node != null; )
                {
                    if (depths.TryGetValue(node.Id, out depth)) break;
                    if (path.Count == MaxDepth) throw new InvalidOperationException("层级循环或过深。");
                    path.Push(node);
                    if (string.IsNullOrEmpty(node.ParentId)) break;
                    var parent = Find(node.ParentId);
                    if (parent == null || !acceptsChild(parent, node))
                        throw new InvalidOperationException("父层级无效。");
                    node = parent;
                }
                while (path.Count != 0)
                {
                    if (++depth > MaxDepth) throw new InvalidOperationException("层级循环或过深。");
                    depths.Add(path.Pop().Id, depth);
                }
            }
        }

        // Roots may have been deleted before their dependants.
        public HashSet<string> DescendantIds(IEnumerable<string> roots)
        {
            var result = new HashSet<string>();
            var pending = new Stack<string>(roots);
            while (pending.Count != 0)
            {
                var id = pending.Pop();
                if (string.IsNullOrEmpty(id) || !result.Add(id)) continue;
                if (children.TryGetValue(id, out var direct))
                    foreach (var child in direct) pending.Push(child.Id);
            }
            return result;
        }
    }
}
