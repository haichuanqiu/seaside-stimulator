using System;
using System.Collections.Generic;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal sealed class BuildWalkPlacementController
    {
        readonly Action<IslandSaveAttachment, bool, ItemNode> save;
        internal HashSet<string> PlacementIds { get; private set; }
        internal bool SyncNewNodesOnly { get; private set; }

        internal BuildWalkPlacementController(Action<IslandSaveAttachment, bool, ItemNode> save) => this.save = save;

        internal string CommitWalkEdit(BuildingSession session, int savedState, Action edit, bool placingNewNodes = false, IslandSaveAttachment attachment = null, bool appendPlacement = false, bool deferSave = false, ItemNode removedItem = null)
        {
            if (session.PendingAppendId != null || PlacementIds != null || SyncNewNodesOnly)
                return "上一次摆放尚未结束";
            int before = session.StateId;
            if (appendPlacement) PlacementIds = new HashSet<string>();
            try
            {
                SyncNewNodesOnly = placingNewNodes;
                edit();
                SyncNewNodesOnly = false;
                var singleItem = before == savedState ? removedItem ?? session.Document.Find(session.PendingAppendId) as ItemNode : null;
                save(attachment, appendPlacement || deferSave, singleItem);
                return null;
            }
            catch (Exception e)
            {
                PlacementIds = null;
                SyncNewNodesOnly = placingNewNodes;
                if (!session.RollbackAppend() && session.StateId != before && session.CanUndo) session.Undo();
                return e.Message;
            }
            finally { SyncNewNodesOnly = false; PlacementIds = null; }
        }
    }
}
