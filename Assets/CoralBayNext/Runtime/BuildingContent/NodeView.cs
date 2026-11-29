using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class NodeView : MonoBehaviour, ISurfaceTagSource
    {
        public string Id { get; private set; }
        public string AssetId { get; private set; }
        public BuildingDefinition Definition { get; private set; }
        IBuildingItemViewPart[] parts = System.Array.Empty<IBuildingItemViewPart>();
        internal void SetParts(IBuildingItemViewPart[] value) => parts = value;
        internal void Apply(CoralBayNext.Model.Buildings.ItemNode item)
        {
            foreach (var part in parts) part.ApplyItem(item);
        }
        public bool HasTag(string tag) => Definition && Definition.HasTag(tag);
        public void Bind(string id, string asset, BuildingDefinition definition = null) { Id = id; AssetId = asset; Definition = definition; }
    }
}
