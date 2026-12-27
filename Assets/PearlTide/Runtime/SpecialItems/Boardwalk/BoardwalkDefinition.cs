using UnityEngine;
using System;
using System.Linq;
using PearlTide.Model.Buildings;
namespace PearlTide.Presentation
{
    public enum PathHeightMode { RaisedDeck, FollowIslandSurface }

    [CreateAssetMenu(menuName="Coral Bay Next/Boardwalk")]
    public sealed class BoardwalkDefinition:BuildingDefinition
    {
        // Combination cards create a deck and separate rails. Only the deck
        // determines whether this path can carry traffic to an entrance.
        internal BoardwalkDefinition Deck => placementDeck ? placementDeck : this;
        internal bool SupportsEntrance => curveKind == BezierPathKind.Ribbon &&
            Deck.curveKind == BezierPathKind.Ribbon &&
            Deck.heightMode == PathHeightMode.RaisedDeck;
        internal const float SlabTop = .175f;
        internal float TopHeight => steppingSlabs ? SlabTop : flagstoneMaterial ? .045f : BoardwalkViewCurrent.DeckHeight;
        public override bool AllowsWaterPlacement => SupportsEntrance || base.AllowsWaterPlacement;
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
        public bool steppingSlabs;
        public BoardwalkDefinition placementDeck;
        public BoardwalkDefinition placementRailing;
        public bool rigidRail;
        public bool solidWoodRail;
        public BoardwalkViewCurrent basePrefab;
        [Min(0)] public float incomePerMinute;
        public override float IncomePerMinute=>incomePerMinute;
    }
}
