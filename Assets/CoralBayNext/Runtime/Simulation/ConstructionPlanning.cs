using System;
using System.Collections.Generic;
using System.Linq;

namespace CoralBayNext.Simulation
{
    public readonly struct ConstructionBudgetPreview
    {
        public long Balance { get; }
        public long EditCost { get; }
        public long ProjectedBalance => checked(Balance - EditCost);
        public bool AllConstructed { get; }
        public bool Paused { get; }

        public ConstructionBudgetPreview(long balance, long editCost, bool allConstructed, bool paused)
        {
            Balance = balance;
            EditCost = editCost;
            AllConstructed = allConstructed;
            Paused = paused;
        }
    }

    // Valid for one financial revision. Grouped edits and deferred payments use full planning.
    public sealed class PlacementBudget
    {
        readonly Dictionary<string, long> paid = new();
        readonly bool immediate;
        readonly long balance;

        public PlacementBudget(ResortLedger ledger, string island)
        {
            balance = ledger.Wallet;
            if (ledger.ConstructionPaused) return;
            foreach (var entry in ledger.Entries)
            {
                if (entry.pending) return;
                if (entry.islandId != island) continue;
                foreach (var part in entry.parts) paid.Add(part.nodeId, part.price);
            }
            immediate = true;
        }

        public bool TryPreview(string id, int price, bool wasSaved, bool present,
            ConstructionBudgetPreview prior, out ConstructionBudgetPreview result)
        {
            result = default;
            if (!immediate || !prior.AllConstructed || prior.Balance != balance) return false;
            paid.TryGetValue(id, out var original);
            long value = wasSaved ? original : Math.Max(0, price);
            long cost = checked(prior.EditCost + (present ? value : -value));
            if (cost > balance) return false;
            result = new ConstructionBudgetPreview(balance, cost, true, false);
            return true;
        }
    }

    public readonly struct ConstructionSpec
    {
        public readonly string DefinitionId;
        public readonly int Price;
        public readonly bool RequiresConstruction, GroupsChildren;

        public ConstructionSpec(string definitionId, int price, bool requiresConstruction, bool groupsChildren)
        {
            DefinitionId = definitionId;
            Price = Math.Max(0, price);
            RequiresConstruction = requiresConstruction;
            GroupsChildren = groupsChildren;
        }
    }

    // Input is a validated, acyclic layout. Iteration order determines queue priority.
    public interface IConstructionLayout
    {
        IEnumerable<string> Ids { get; }
        string ParentOf(string id);
        ConstructionSpec Describe(string id);
    }

    public partial class ResortLedger
    {
        public ConstructionBudgetPreview Preview(string island, IEnumerable<string> previous, IConstructionLayout next)
        {
            var preview = CopyConstructionQueue();
            preview.ApplyLayout(island, previous, next);
            var paid = new Dictionary<string, (long price, bool pending)>();
            foreach (var entry in Entries)
                if (entry.islandId == island)
                    foreach (var part in entry.parts) paid.Add(part.nodeId, (part.price, entry.pending));

            long cost = 0;
            checked
            {
                foreach (var entry in preview.Entries)
                {
                    if (entry.islandId != island) continue;
                    foreach (var part in entry.parts)
                    {
                        if (!paid.TryGetValue(part.nodeId, out var old)) cost += part.price;
                        else if (old.pending) cost += part.price - old.price;
                        paid.Remove(part.nodeId);
                    }
                }
                foreach (var removed in paid.Values)
                    if (!removed.pending) cost -= removed.price;
            }
            preview.ProcessQueue();
            return new ConstructionBudgetPreview(Wallet, cost, !preview.Entries.Any(e => e.pending), ConstructionPaused);
        }

        public void ApplyLayout(string island, IEnumerable<string> previous, IConstructionLayout next)
        {
            var before = new HashSet<string>(previous);
            var after = new HashSet<string>(next.Ids);
            foreach (var id in before)
                if (!after.Contains(id)) RemoveBuilding(island, id);

            var pending = state.construction.Where(e => e.pending && e.islandId == island && after.Contains(e.nodeId))
                .ToDictionary(e => e.nodeId);
            // Fold each nested order directly into its outermost pending ancestor.
            // A single snapshot avoids scanning the queue for every root/child pair.
            var merged = new HashSet<ConstructionEntry>();
            foreach (var child in pending.Values)
            {
                var root = child;
                for (var p = next.ParentOf(child.nodeId); p != null; p = next.ParentOf(p))
                    if (pending.TryGetValue(p, out var ancestor)) root = ancestor;
                if (root == child) continue;
                root.parts.AddRange(child.parts);
                merged.Add(child);
            }
            state.construction.RemoveAll(merged.Contains);
            foreach (var child in merged) pending.Remove(child.nodeId);
            foreach (var entry in pending.Values)
            {
                entry.parts.RemoveAll(part =>
                {
                    for (var id = part.nodeId; id != null; id = next.ParentOf(id))
                        if (id == entry.nodeId) return false;
                    before.Remove(part.nodeId); // Requeue the moved item under its new owner.
                    return true;
                });
                long total = 0;
                foreach (var part in entry.parts)
                {
                    var spec = next.Describe(part.nodeId);
                    if (spec.DefinitionId != null)
                    {
                        part.price = spec.Price;
                        part.definitionId = spec.DefinitionId;
                    }
                    if (part.nodeId == entry.nodeId) entry.definitionId = part.definitionId;
                    total = checked(total + part.price);
                }
                entry.price = total;
            }
            pendingIds = null;

            var groups = new Dictionary<string, List<ConstructionPart>>();
            var ordered = new List<List<ConstructionPart>>();
            foreach (var id in next.Ids)
            {
                if (before.Contains(id)) continue;
                var spec = next.Describe(id);
                if (!spec.RequiresConstruction) continue;
                var part = new ConstructionPart { nodeId = id, definitionId = spec.DefinitionId, price = spec.Price };
                string root = id;
                for (var p = next.ParentOf(id); p != null; p = next.ParentOf(p))
                {
                    if (pending.TryGetValue(p, out var entry))
                    {
                        Append(entry, part);
                        root = null;
                        break;
                    }
                    if (!before.Contains(p) && next.Describe(p).GroupsChildren) root = p;
                }
                if (root == null) continue;
                if (!groups.TryGetValue(root, out var group))
                {
                    groups.Add(root, group = new List<ConstructionPart>());
                    ordered.Add(group);
                }
                if (root == id) group.Insert(0, part);
                else group.Add(part);
            }
            // The queue is global. Once a group is deferred, every later group waits.
            bool defer = ConstructionPaused || state.construction.Exists(entry => entry.pending);
            foreach (var parts in ordered) defer = EnqueueGroup(island, parts, defer);
        }

        public void AddSingle(string island, ConstructionPart part, Func<string,string> parentOf)
        {
            for (var p = parentOf(part.nodeId); p != null; p = parentOf(p))
            {
                var entry = state.construction.Find(x => x.pending && x.islandId == island && x.nodeId == p);
                if (entry == null) continue;
                Append(entry, part);
                return;
            }
            AddGroup(island, new List<ConstructionPart> { part });
        }

        void Append(ConstructionEntry entry, ConstructionPart part)
        {
            entry.price = checked(entry.price + part.price);
            entry.parts.Add(part);
            pendingIds = null;
        }
    }
}
