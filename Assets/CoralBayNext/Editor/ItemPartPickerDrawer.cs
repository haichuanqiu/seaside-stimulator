using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    [CustomPropertyDrawer(typeof(ItemPartPickerAttribute))]
    public sealed class ItemPartPickerDrawer : PropertyDrawer
    {
        static readonly string[] Keys = ItemParts.Keys.Where(k => !ItemParts.Create(k).IsAttachment)
            .OrderBy(k => k, StringComparer.Ordinal).ToArray();
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            int current = Array.IndexOf(Keys,property.stringValue);
            int chosen = EditorGUI.Popup(position,label.text,current,Keys);
            if (chosen >= 0 && chosen != current) property.stringValue = Keys[chosen];
            EditorGUI.EndProperty();
        }
    }
}
