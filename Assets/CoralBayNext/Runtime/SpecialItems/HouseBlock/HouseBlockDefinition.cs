using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/House Block")]
    public sealed class HouseBlockDefinition : BuildingDefinition
    {
        public HouseBlockView basePrefab;
        public bool editableEaves = true;
        [Range(0,5)] public float defaultEave = .6f;
    }
}
