using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/House")]
    public sealed class HouseDefinition:BuildingDefinition
    {
        public GameObject prefab;
        public TextAsset assembly;
        public float firstFloorElevation=.24f;
        public float roofElevation=3.54f;
    }
}
