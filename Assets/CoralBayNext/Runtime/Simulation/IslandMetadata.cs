using System;
using System.Collections.Generic;

namespace CoralBayNext.Simulation
{
    // Only stable IDs cross the layout boundary. Packed node slots can change after deletion.
    [Serializable]
    public sealed class IslandMetadata
    {
        public string islandId;
        public string defaultDockId;
        public List<string> dockOrder = new();

        public void ReconcileDocks(IEnumerable<string> ids)
        {
            var live = new HashSet<string>();
            foreach (var id in ids)
                if (!string.IsNullOrEmpty(id) && live.Add(id) && !dockOrder.Contains(id)) dockOrder.Add(id);
            dockOrder.RemoveAll(id => !live.Contains(id));
            if (!live.Contains(defaultDockId))
                defaultDockId = dockOrder.Count == 0 ? "" : dockOrder[0];
        }
    }

    public static class DockClearance
    {
        // The pier has an L-shaped access bridge. The catamaran approaches along local +Z.
        public static bool Fits(Func<float, float, float> depth, float minimum)
        {
            if (!(minimum > 0)) return false;
            for (int z = -6; z <= 6; z += 2)
                for (int x = -1; x <= 1; x++)
                    if (!(depth(x, z) >= minimum)) return false;
            for (int x = -9; x < -1; x += 2)
                if (!(depth(x, 4) >= minimum && depth(x, 6) >= minimum)) return false;
            for (int z = -15; z <= 7; z += 2)
                for (int x = 3; x <= 9; x++)
                    if (!(depth(x, z) >= minimum)) return false;
            return true;
        }
    }
}
