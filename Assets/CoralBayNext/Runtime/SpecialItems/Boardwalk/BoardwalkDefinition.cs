using UnityEngine;
using CoralBayNext.Model.Buildings;
namespace CoralBayNext.Presentation
{
    public enum PathHeightMode { FixedHeight, FollowIslandSurface }

    [CreateAssetMenu(menuName="Coral Bay Next/Boardwalk")]
    public sealed class BoardwalkDefinition:BuildingDefinition
    {
        public BezierPathKind curveKind;
        public PathHeightMode heightMode;
        public Material flagstoneMaterial;
        public BoardwalkDefinition placementDeck;
        public BoardwalkDefinition placementRailing;
        public BoardwalkViewCurrent basePrefab;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
