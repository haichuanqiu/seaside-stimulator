using System;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    // A live query, not a second snapshot. Some child views are siblings in the scene
    // to avoid inheriting their parent's non-uniform scale. Follow the saved relation.
    public readonly struct CompletedLayout
    {
        readonly BuildingDocument layout;
        readonly Func<string,bool> isPending;

        public CompletedLayout(BuildingDocument layout, Func<string,bool> isPending)
        {
            this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
            this.isPending = isPending;
        }

        public bool Includes(BuildingNode node)
        {
            if (node == null) return false;
            if (isPending == null) return true;
            for (var current = node; current != null; current = layout.Find(current.parentId))
                if (isPending(current.id)) return false;
            return true;
        }

        public bool Includes(string id) => Includes(layout.Find(id));
    }
}
