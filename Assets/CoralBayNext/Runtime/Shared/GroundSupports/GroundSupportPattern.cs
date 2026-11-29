using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class GroundSupportPattern : MonoBehaviour, IBuildingItemSetup
    {
        [SerializeField] bool fromFoot;
        [Tooltip("Leave empty to fit every mesh in this model.")]
        [SerializeField] string meshName;
        public bool FromFoot => fromFoot;
        public bool Matches(Transform mesh) => string.IsNullOrEmpty(meshName) || mesh.name == meshName;
        public void InitializeView(NodeView root) => root.gameObject.AddComponent<GroundedPosts>().Configure(this);
    }
}
