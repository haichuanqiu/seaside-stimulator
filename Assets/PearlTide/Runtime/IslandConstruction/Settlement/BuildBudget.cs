using PearlTide.Model.Buildings;
using PearlTide.Simulation;

namespace PearlTide.Presentation
{
    // One preview per document/finance revision. Never reuse a delta after changing islands or saving.
    internal sealed class BuildBudget
    {
        BuildingSession session;
        int revision, financialRevision;
        bool valid;
        ConstructionBudgetPreview last;

        internal void Invalidate()
        {
            session = null;
            valid = false;
        }

        internal bool IsCurrent(BuildingSession active, EconomyManager economy) =>
            session == active && revision == active.Revision && financialRevision == economy.FinancialRevision;

        internal ConstructionBudgetPreview Quote(BuildingSession active, BuildingDocument saved, string island,
            EconomyManager economy, ConstructionSettlement settlement)
        {
            var leaf = active.ChangedItem;
            bool incremental = valid && active == session && revision == active.Revision - 1 &&
                financialRevision == economy.FinancialRevision && leaf != null;
            session = active;
            revision = active.Revision;
            financialRevision = economy.FinancialRevision;
            valid = false;
            if (!incremental || !settlement.TryPreviewLeaf(economy, island, leaf,
                saved.Find(leaf.id) != null, active.Document.Find(leaf.id) != null, last, out var preview))
                preview = settlement.Preview(economy, island, saved, active.Document);
            valid = true;
            return last = preview;
        }
    }
}
