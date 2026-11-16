using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Water Slide")]
    public sealed class WaterSlideDefinition:BuildingDefinition
    {
        public WaterSlideView basePrefab;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
