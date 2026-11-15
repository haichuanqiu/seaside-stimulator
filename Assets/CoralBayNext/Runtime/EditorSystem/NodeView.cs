using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class NodeView : MonoBehaviour
    {
        public string Id { get; private set; }
        public string AssetId { get; private set; }
        public void Bind(string id, string asset) { Id = id; AssetId = asset; }
    }
}
