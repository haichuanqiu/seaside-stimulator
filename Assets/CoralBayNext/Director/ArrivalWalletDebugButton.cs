using System;
using CoralBayNext.Presentation;
using UnityEngine;

namespace CoralBayNext.Director
{
    [DisallowMultipleComponent]
    public sealed class ArrivalWalletDebugButton : MonoBehaviour
    {
        [SerializeField] GlobalEconomyManager globalEconomy;

        void OnGUI()
        {
            var wallet = globalEconomy ? globalEconomy.Economy : null;
            if (wallet == null) return;
            if (GUI.Button(new Rect(16, Screen.height - 92, 130, 38), "+1,000 金币"))
                wallet.AddMoney(100000000, DateTime.UtcNow);
        }
    }
}
