using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class NodeView : MonoBehaviour, ISurfaceTagSource
    {
        [field: SerializeField] public string Id { get; private set; }
        [field: SerializeField] public string AssetId { get; private set; }
        [field: SerializeField] public BuildingDefinition Definition { get; private set; }
        internal FixedBuildingProfiles FixedProfiles { get; set; }
        IBuildingItemViewPart[] parts = System.Array.Empty<IBuildingItemViewPart>();
        internal void SetParts(IBuildingItemViewPart[] value) => parts = value;
        internal void Apply(PearlTide.Model.Buildings.ItemNode item)
        {
            foreach (var part in parts) part.ApplyItem(item);
            if(FixedProfiles)FixedProfiles.Refresh();
        }
        public bool HasTag(string tag) => Definition && Definition.HasTag(tag);
        public void Bind(string id, string asset, BuildingDefinition definition = null) { Id = id; AssetId = asset; Definition = definition; }
    }
}
