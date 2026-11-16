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
            label.text=definition.displayName+"  ·  "+definition.constructionPrice.ToString("N0");
            icon.sprite=definition.icon;
            icon.enabled=definition.icon;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(()=>choose());
        }
    }
}
