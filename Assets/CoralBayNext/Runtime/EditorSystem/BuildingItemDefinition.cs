using UnityEngine;
using UnityEngine.Serialization;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public sealed class BuildingItemDefinition:BuildingDefinition
    {
        public GameObject prefab;
        [Tooltip("Yaw correction when facing the player during Walk In placement.")]
        public float walkPlacementYawOffset;
        [FormerlySerializedAs("supportsRoomBlocks")]
        [Tooltip("This item can support structural placement.")]
        public bool supportsStructuralPlacement;
    }
}
