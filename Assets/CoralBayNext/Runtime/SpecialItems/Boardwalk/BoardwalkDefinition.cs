using UnityEngine;
using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
namespace CoralBayNext.Presentation
{
    public enum PathHeightMode { FixedHeight, FollowIslandSurface }

    [CreateAssetMenu(menuName="Coral Bay Next/Boardwalk")]
    public sealed class BoardwalkDefinition:BuildingDefinition
    {
        public override bool AllowsWaterPlacement => (curveKind == BezierPathKind.Ribbon && heightMode == PathHeightMode.FixedHeight) || base.AllowsWaterPlacement;
        public override string NodeKind => BoardwalkNode.Kind;
        public override bool CanReplaceWith(BuildingDefinition other) =>
            base.CanReplaceWith(other) && other is BoardwalkDefinition path && path.curveKind == curveKind;

        public override bool AcceptsSavedNode(BuildingDocument document, BuildingNode node, Func<string,BuildingDefinition> find)
        {
            if (node is not BoardwalkNode path || path.curve == null || path.curve.Kind != curveKind) return false;
            foreach (var point in path.points)
            {
                if (point.target?.anchor != "socket") continue;
                var host = document.Find(point.target.targetId);
                if (host == null || find(host.AssetId) is not BuildingItemDefinition item || !item.prefab) return false;
                if (item.prefab.GetComponentsInChildren<IslandAnchorSocket>(true).Count(socket => socket.anchorId == point.target.pointId) != 1) return false;
            }
            return true;
        }

        public BezierPathKind curveKind;
        public PathHeightMode heightMode;
        public Material flagstoneMaterial;
        public BoardwalkDefinition placementDeck;
        public BoardwalkDefinition placementRailing;
        public bool rigidRail;
        public bool solidWoodRail;
        public BoardwalkViewCurrent basePrefab;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
