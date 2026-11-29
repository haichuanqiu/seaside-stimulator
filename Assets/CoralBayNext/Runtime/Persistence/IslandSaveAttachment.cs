using System;

namespace CoralBayNext.Presentation
{
    // Optional island-scoped JSON committed atomically with an item edit.
    [Serializable]
    public sealed class IslandSaveAttachment
    {
        public string folder, json;
    }
}
