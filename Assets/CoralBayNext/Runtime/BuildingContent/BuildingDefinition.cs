using System;
using System.Linq;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class BuildingDefinition : ScriptableObject
    {
        public string id;
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public abstract string NodeKind { get; }
        public virtual IBuildingPlacementTool PlacementTool => null;
        public virtual bool SubmergedPlacement => false;
        public virtual bool AllowsWaterPlacement => HasTag("water-surface");
        public virtual Vector3 PlacementOriginOffset => Vector3.zero;
        public virtual bool IsAvailable => true;
        public virtual bool AcceptsSavedNode(CoralBayNext.Model.Buildings.BuildingDocument document, CoralBayNext.Model.Buildings.BuildingNode node, Func<string,BuildingDefinition> find) => node.Type == NodeKind && IsAvailable;
        public virtual bool CanReplaceWith(BuildingDefinition other) => other && other.itemType == itemType;
        [Min(0), Tooltip("Construction cost, paid when the island layout is saved.")]
        public int constructionPrice=100;
        public bool requiresConstruction = true;
        public Sprite icon;
        public CurveEdgeProvider edgeProvider;
        [Tooltip("Unique item type used for replacement, e.g. bed. General tags do not determine replacement.")]
        public string itemType;
        public virtual float IncomePerMinute=>0;
        public bool canCreateDirectly = true;
        public virtual bool CanPlaceFromHandbook => canCreateDirectly;
        [Tooltip("Instantiated only while this special type is selected or supplies ancestor context.")]
        public SpecialEditorUIView editorUIPrefab;
        [Tooltip("Optional factory for a new node kind. Definitions sharing a kind use the same prefab.")]
        public SpecialBuildingHandler editorFactoryPrefab;
        [Tooltip("Optional custom adjustment panel for editors that support it.")]
        public MonoBehaviour adjustmentPanelPrefab;
        public string[] tags=Array.Empty<string>();
        [Tooltip("Ordered shortcut tags. Configure their handbook categories on BuildCategorySidebar.")]
        public string[] shortcutTags = Array.Empty<string>();
        public bool HasTag(string tag)=>tags!=null&&tags.Any(value=>string.Equals(value,tag,StringComparison.OrdinalIgnoreCase));
    }
}
