using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Water Slide")]
    public sealed class WaterSlideDefinition:BezierStairDefinition
    {
        public override string NodeKind => SlideNode.Kind;
        public WaterSlideView basePrefab;
        public bool withLanding;
        public override IBuildingPlacementTool PlacementTool=>withLanding ? null : base.PlacementTool;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
