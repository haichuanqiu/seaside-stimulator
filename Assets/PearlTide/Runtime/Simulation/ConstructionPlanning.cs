using System;
using System.Collections.Generic;
using System.Linq;

namespace PearlTide.Simulation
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


}
