using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Serialization;

namespace CoralBayNext.Presentation
{
    public abstract class BuildingDefinition : ScriptableObject
    {
        public string id,displayName;
        [Min(0), Tooltip("Construction cost, paid when the island layout is saved.")]
        public int constructionPrice=100;
        public bool requiresConstruction = true;
        public Sprite icon;
        public CurveEdgeProvider edgeProvider;
        [Tooltip("Unique item type used for replacement, e.g. bed. General tags do not determine replacement.")]
        public string itemType;
        public virtual float IncomePerMinute=>0;
        public bool canCreateDirectly = true;
        [Tooltip("Instantiated only while this special type is selected or supplies ancestor context.")]
        public SpecialEditorUIView editorUIPrefab;
        [FormerlySerializedAs("houseAdjustmentPrefab")]
        [Tooltip("Optional custom adjustment panel for editors that support it.")]
        public MonoBehaviour adjustmentPanelPrefab;
        public string[] tags=Array.Empty<string>();
        public bool HasTag(string tag)=>tags!=null&&tags.Any(value=>string.Equals(value,tag,StringComparison.OrdinalIgnoreCase));
    }
}
