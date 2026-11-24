using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class PresetBookView : MonoBehaviour
    {
        public Button entry, close;
        public GameObject panel;
        public Text heading;
        public RectTransform content;
        public ItemChoiceCard row;
        readonly List<ItemChoiceCard> rows = new();

        public void Open(IEnumerable<BuildingDefinition> definitions, Predicate<BuildingDefinition> available,
            Func<BuildingDefinition,bool> newlyUnlocked)
        {
            int i = 0;
            foreach (var d in definitions.OrderByDescending(d => newlyUnlocked?.Invoke(d) == true)
                         .ThenByDescending(d => available(d)).ThenBy(d => d.displayName))
            {
                if (i == rows.Count) rows.Add(Instantiate(row, content, false));
                var card = rows[i++];
                card.Bind(d, () => {});
                bool unlocked = available(d);
                card.label.text = d.displayName + "\n" + (!unlocked ? "未解锁" :
                    newlyUnlocked?.Invoke(d) == true ? "新解锁" : "已解锁");
                if (card.icon) card.icon.color = unlocked ? Color.white : new Color(.51f,.55f,.55f,1);
                card.button.interactable = false;
                card.gameObject.SetActive(true);
            }
            for (; i<rows.Count; i++) rows[i].gameObject.SetActive(false);
            heading.text = newlyUnlocked != null ? "新解锁的建造预设" : "建造预设手册";
            panel.SetActive(true);
        }
    }
}
