using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Water Slide")]
    public sealed class WaterSlideDefinition:BuildingDefinition
    {
        public override string NodeKind => SlideNode.Kind;
        public WaterSlideView basePrefab;
        public override Vector3 PlacementOriginOffset => basePrefab.NewSlideStairFoot();
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
