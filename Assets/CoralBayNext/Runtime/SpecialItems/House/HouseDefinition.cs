using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/House")]
    public sealed class HouseDefinition:BuildingDefinition
    {
        public TextAsset assembly;
        [Tooltip("Runtime container for the house and its child objects.")] public GameObject contentPrefab;
        public float firstFloorElevation=.24f;
        public float roofElevation=3.54f;
    }
}

