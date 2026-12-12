using CoralBayNext.Model.Buildings;
using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public class BuildingItemDefinition:BuildingDefinition
    {
        public override string NodeKind => ItemNode.Kind;
        public override bool IsAvailable => prefab;
        public override bool CanReplaceWith(BuildingDefinition other)
        {
            if (!base.CanReplaceWith(other) || other is not BuildingItemDefinition target) return false;
            int required = target.PlacementTool?.RequiredSupports ?? 0;
            return required == 0 || required == PlacementTool?.RequiredSupports;
        }

        public override bool AcceptsSavedNode(BuildingDocument document, BuildingNode node, Func<string,BuildingDefinition> find)
        {
            if (!base.AcceptsSavedNode(document,node,find) || node is not ItemNode item) return false;
            // Prefab-authored supports have no placement overrides in the layout.
            return item.hammockEnds == null || item.hammockEnds.Length == PlacementTool?.RequiredSupports;
        }
        public GameObject prefab;
        public BuildingItemDefinition pairedWindow,pairedCurtain;
        [Tooltip("Local rail center for a fitted curtain, measured from this prefab's origin.")]
        public Vector3 curtainRailCenter;
        [Min(0)] public float curtainRailWidth;
        [Tooltip("Vertical distance from the rail center to the curtain hem."), Min(0)]
        public float curtainDrop;
        [NonSerialized] GameObject inspectedPrefab;
        IBuildingPlacementTool placementTool;
        public override IBuildingPlacementTool PlacementTool
        {
            get
            {
                if (prefab != inspectedPrefab)
                {
                    inspectedPrefab = prefab;
                    placementTool = prefab ? prefab.GetComponentInChildren<IBuildingPlacementTool>(true) : null;
                }
                return placementTool;
            }
        }
        [Tooltip("Yaw correction when facing the player during Walk In placement.")]
        public float walkPlacementYawOffset;
        [Tooltip("This item can support structural placement.")]
        public bool supportsStructuralPlacement;
    }
}

