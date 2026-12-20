using System;
using CoralBayNext.Presentation;
using UnityEngine;

namespace CoralBayNext.Director
{
    [DisallowMultipleComponent]
    public sealed class ArrivalWalletDebugButton : MonoBehaviour
    {
        [SerializeField] GlobalEconomyManager globalEconomy;

        GUIStyle buttonStyle;
        ArrivalFlow flow;
        void Start() => flow = FindFirstObjectByType<ArrivalFlow>();

        void OnGUI()
        {
            if (flow && flow.IsEntering) return;
            var wallet = globalEconomy ? globalEconomy.Economy : null;
            if (wallet == null) return;
            if (buttonStyle == null)
            {
                var plate = Resources.Load<Sprite>("CoralBayNext/InteractionPlate");
                buttonStyle = new GUIStyle
                {
                    alignment = TextAnchor.MiddleCenter,
                    border = new RectOffset(8, 8, 8, 8),
                    fontSize = 14
                };
                buttonStyle.normal.background = plate.texture;
                buttonStyle.normal.textColor = new Color32(255, 245, 220, 255);
            }
            var original = GUI.backgroundColor;
            GUI.backgroundColor = new Color32(40, 65, 66, 248);
            bool clicked = GUI.Button(new Rect(20, Screen.height - 102, 130, 30), GameText.Get("ArrivalWalletDebugButton.OnGUI"), buttonStyle);
            GUI.backgroundColor = original;
            if (clicked)
                wallet.AddMoney(100000000, DateTime.UtcNow);
        }
    }
}
