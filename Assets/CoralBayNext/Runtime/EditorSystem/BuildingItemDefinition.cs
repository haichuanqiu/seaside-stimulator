using UnityEngine;
using UnityEngine.Serialization;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public sealed class BuildingItemDefinition:BuildingDefinition
    {
        public GameObject prefab;
        [FormerlySerializedAs("supportsRoomBlocks")]
        [Tooltip("This item can support structural placement.")]
        public bool supportsStructuralPlacement;
    }
}
