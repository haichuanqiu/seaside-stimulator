using System;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class ItemChoiceCard : MonoBehaviour
    {
        public Button button;
        public Image icon;
        public Text label;
        public void Bind(BuildingDefinition definition,Action choose)
        {
            label.text=definition.displayName;
            icon.sprite=definition.icon;
            icon.enabled=definition.icon;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(()=>choose());
        }
    }
}
