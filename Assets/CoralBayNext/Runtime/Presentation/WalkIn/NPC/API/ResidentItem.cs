using System.Collections.Generic;

namespace CoralBayNext.Presentation
{
    // Only world items register as nearby things to discover. Built-in activities belong to their resident.
    public abstract class ResidentItem : ResidentActivity, ITaggedSource
    {
        public const string Nearby = "resident-play";
        public const string ReturnItem = "resident-return";
        public const string Facility = "resident-facility";
        static readonly List<ResidentItem> enabledItems = new();
        internal static IReadOnlyList<ResidentItem> Items => enabledItems;
        protected abstract string ActivityTag { get; }
        public bool HasTag(string tag) => tag == ActivityTag;
        protected override bool Required => HasTag(ReturnItem);
        protected virtual void OnEnable() => enabledItems.Add(this);
        protected virtual void OnDisable() => enabledItems.Remove(this);
    }
}
