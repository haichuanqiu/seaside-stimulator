using System;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    // For appearance-only transactions. Undo/redo and unrelated edits use normal synchronization.
    internal sealed class LocalViewEdit
    {
        string target;
        Func<bool> refresh;

        internal void Execute(BuildingSession session, string id, Action edit, Func<bool> update)
        {
            if (refresh != null) throw new InvalidOperationException("Nested local view edit");
            target = id;
            refresh = update;
            try { session.WithUpdateScope(id, edit); }
            finally { target = null; refresh = null; }
        }

        internal bool AppliesTo(BuildingSession session) => refresh != null && session.NodeUpdateScope == target;
        internal bool TryRefresh(BuildingSession session) => AppliesTo(session) && session.IsUserCommit && refresh();
    }
}
