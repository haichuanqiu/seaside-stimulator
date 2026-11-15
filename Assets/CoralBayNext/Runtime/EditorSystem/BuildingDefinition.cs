using System;
using System.Linq;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class BuildingDefinition : ScriptableObject
    {
        public string id,displayName;
        public Sprite icon;
        [Tooltip("Unique item type used for replacement, e.g. bed. General tags do not determine replacement.")]
        public string itemType;
        public bool canCreateDirectly = true;
        [Tooltip("Instantiated only while this special type is selected or supplies ancestor context.")]
        public SpecialEditorUIView editorUIPrefab;
        [Tooltip("Optional custom adjustment panel instantiated while this item is selected in house building mode.")]
        public HouseAdjustmentPanel houseAdjustmentPrefab;
        public string[] tags=Array.Empty<string>();
        public bool HasTag(string tag)=>tags!=null&&tags.Any(value=>string.Equals(value,tag,StringComparison.OrdinalIgnoreCase));
    }
}
