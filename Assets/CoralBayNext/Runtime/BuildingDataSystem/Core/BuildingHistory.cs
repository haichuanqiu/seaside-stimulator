using System.Collections.Generic;
using System.Linq;

namespace CoralBayNext.Model.Buildings
{
    // Each full edit stores the inactive side only. Capture a fresh copy when
    // crossing the cursor so subsequent leaf edits cannot mutate history.
    internal sealed class BuildingHistory
    {
        internal sealed class Edit
        {
            internal BuildingNode[] parts;
            internal ItemNode item;
            internal bool inserted;
            internal BuildingDocument snapshot;
            internal int beforeState, afterState;

            // An automatic follow-up can change nodes outside a small delta.
            // Reconstruct the original state once before folding it in.
            internal void Merge(BuildingDocument current, int nextState)
            {
                if (snapshot == null)
                {
                    snapshot = current.Copy();
                    var delta = parts ?? new BuildingNode[] { item };
                    if (inserted)
                    {
                        var ids = new HashSet<string>(delta.Select(n => n.id));
                        snapshot.nodes.RemoveAll(n => ids.Contains(n.id));
                    }
                    else
                        foreach (var node in delta) snapshot.nodes.Add(node.Copy());
                    parts = null;
                    item = null;
                }
                afterState = nextState;
            }

            internal BuildingDocument Swap(BuildingDocument current)
            {
                var target = snapshot;
                snapshot = current.Copy();
                return target;
            }
        }

        const int Capacity = 80;
        readonly List<Edit> entries = new();
        int cursor;
        internal bool CanUndo => cursor > 0;
        internal bool CanRedo => cursor < entries.Count;
        internal Edit Latest => CanUndo && !CanRedo ? entries[cursor - 1] : null;

        internal void Record(Edit edit)
        {
            entries.RemoveRange(cursor, entries.Count - cursor);
            entries.Add(edit);
            if (entries.Count > Capacity) entries.RemoveAt(0);
            cursor = entries.Count;
        }

        internal Edit Undo() => CanUndo ? entries[--cursor] : null;
        internal Edit Redo() => CanRedo ? entries[cursor++] : null;

        internal void Clear()
        {
            entries.Clear();
            cursor = 0;
        }
    }
}
