using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Boardwalk")]
    public sealed class BoardwalkDefinition:BuildingDefinition
    {
        public BoardwalkViewCurrent basePrefab;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
