using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/House")]
    public sealed class HouseDefinition:BuildingDefinition
    {
        public override bool AllowsWaterPlacement => HasTag("water") || base.AllowsWaterPlacement;
        public override string NodeKind => HouseNode.Kind;
        public TextAsset assembly;
        [Tooltip("For a full building layout, the local entrance node used to connect a boardwalk. Leave empty for simple assemblies.")]
        public string layoutEntranceId;
        [Tooltip("Runtime container for the house and its child objects.")] public GameObject contentPrefab;
        [Tooltip("Platform placed with this house.")] public BuildingItemDefinition foundation;
        public float firstFloorElevation=.24f;
        [Tooltip("Default block for placement and stacking.")] public HouseBlockDefinition defaultBlock;
        public float roofElevation=3.54f;
        [Min(0), Tooltip("Income generated per minute by one completed house.")]
        public float incomePerMinute=100f;
        public override float IncomePerMinute=>incomePerMinute;
    }
}

