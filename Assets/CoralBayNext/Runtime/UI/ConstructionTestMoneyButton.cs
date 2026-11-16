using System;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(Button))]
    public sealed class ConstructionTestMoneyButton : MonoBehaviour
    {
        public GlobalEconomyManager globalEconomy;
        Button button;
        void Awake(){button=GetComponent<Button>();button.onClick.AddListener(AddMoney);}
        void OnDestroy(){if(button)button.onClick.RemoveListener(AddMoney);}
        void AddMoney(){if(!globalEconomy||globalEconomy.Economy==null)return;try{globalEconomy.Economy.AddMoney(1000,DateTime.UtcNow);}catch(Exception error){Debug.LogError("测试加钱失败："+error.Message);}}
    }
}
