using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public sealed class BuildingItemDefinition:BuildingDefinition
    {
        public GameObject prefab;
        [Tooltip("Room blocks may be placed on the top of this structure in house building mode.")]
        public bool supportsRoomBlocks;
    }
}
