using CoralBayNext.Model.Buildings;
using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class ItemPartPickerAttribute : PropertyAttribute { }

    [CreateAssetMenu(menuName="Coral Bay Next/Building Item")]
    public class BuildingItemDefinition:BuildingDefinition
    {
        [SerializeField, ItemPartPicker] string[] initialParts = Array.Empty<string>();

        public bool Includes<T>() where T : ItemPart
        {
            foreach (var key in initialParts)
                if (ItemParts.Matches<T>(key)) return true;
            return false;
        }

        public ItemNode CreateNode() => Initialize(new ItemNode { itemId = id });

        public ItemNode Initialize(ItemNode node)
        {
            if (node.itemId != id) throw new InvalidOperationException("Wrong item definition: " + node.itemId);
            foreach (var key in initialParts) node.AddPart(ItemParts.Create(key));
            return node;
        }

        public override string NodeKind => ItemNode.Kind;
        public override bool SubmergedPlacement => Includes<PlatformPart>() && Includes<DryVolumePart>();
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
            foreach (var key in initialParts)
            {
                bool found = false;
                foreach (var part in item.Parts)
                    if (ItemParts.Key(part) == key) { found = true; break; }
                if (!found) return false;
            }
            foreach (var part in item.Parts)
                if (!part.IsAttachment && Array.IndexOf(initialParts, ItemParts.Key(part)) < 0) return false;
            // Prefab-authored supports have no placement overrides in the layout.
            return item.Get<SuspensionPart>()?.ends == null || item.Get<SuspensionPart>()?.ends.Length == PlacementTool?.RequiredSupports;
        }
        public GameObject prefab;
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

