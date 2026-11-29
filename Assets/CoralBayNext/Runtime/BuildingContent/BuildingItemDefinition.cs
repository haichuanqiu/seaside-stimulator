using CoralBayNext.Model.Buildings;
using System;
using UnityEngine;
using UnityEngine.Serialization;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public sealed class BuildingItemDefinition:BuildingDefinition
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
            // Older items can rely on anchors authored directly on their prefab.
            return item.hammockEnds == null || item.hammockEnds.Length == PlacementTool?.RequiredSupports;
        }
        public GameObject prefab;
        GameObject inspectedPrefab;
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
        [FormerlySerializedAs("supportsRoomBlocks")]
        [Tooltip("This item can support structural placement.")]
        public bool supportsStructuralPlacement;
    }
}
