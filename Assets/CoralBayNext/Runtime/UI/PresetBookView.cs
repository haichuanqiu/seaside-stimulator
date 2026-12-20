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

        readonly List<Image> statusMarks = new();

        public void Open(IEnumerable<BuildingDefinition> definitions, Predicate<BuildingDefinition> available, Func<BuildingDefinition, bool> newlyUnlocked)
        {
            var lockedMark = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Lock);
            var newMark = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Star);
            int used = 0, unlocked = 0;
            foreach (var item in definitions.OrderByDescending(d => newlyUnlocked?.Invoke(d) ?? false)
                .ThenByDescending(d => available(d)).ThenBy(d => d.displayName))
            {
                if (used == rows.Count)
                {
                    var card = Instantiate(row, content, false);
                    rows.Add(card);
                    statusMarks.Add(BuildActionIcon.Stamp(card.transform, "Collection status", Vector2.one,
                        new Vector2(-14, -14), 22));
                }
                var entry = rows[used];
                bool owned = available(item);
                if (owned) unlocked++;
                entry.Bind(item, null, showPrice: false);
                var badge = statusMarks[used++];
                badge.sprite = !owned ? lockedMark : newlyUnlocked?.Invoke(item) == true ? newMark : null;
                badge.enabled = badge.sprite;
                entry.icon.color = owned ? Color.white : new Color(.51f,.55f,.55f,1);
                entry.button.interactable = false;
                entry.gameObject.SetActive(true);
            }
            for (int i = used; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
            heading.text = newlyUnlocked != null ? GameText.Get("PresetBookView.Open") : GameText.Format("PresetBookView.Open.2", unlocked, used);
            panel.SetActive(true);
        }
    }
}
