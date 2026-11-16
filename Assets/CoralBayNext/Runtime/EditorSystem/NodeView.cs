using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class NodeView : MonoBehaviour
    {
        public string Id { get; private set; }
        public string AssetId { get; private set; }
        public BuildingDefinition Definition { get; private set; }
        public void Bind(string id, string asset, BuildingDefinition definition = null) { Id = id; AssetId = asset; Definition = definition; }
    }
}
