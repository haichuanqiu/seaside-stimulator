using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // The handbook prefab defines column count, padding and cell size. Keep a captured
    // pointer's card alive when scrolling past it so a railing can still be dragged out.
    internal sealed class HandbookItemGrid
    {
        readonly ScrollRect scroll;
        readonly GridLayoutGroup grid;
        readonly ItemChoiceCard prefab;
        readonly List<ItemChoiceCard> pool = new();
        readonly HashSet<ItemChoiceCard> inUse = new();
        readonly Dictionary<int,ItemChoiceCard> visible = new();
        readonly List<int> recycle = new();
        IReadOnlyList<BuildingDefinition> items = Array.Empty<BuildingDefinition>();
        Action<ItemChoiceCard,BuildingDefinition> bind;
        string highlighted;
        int lastFirst = -1, lastEnd = -1;

        internal HandbookItemGrid(ScrollRect scroll, ItemChoiceCard prefab)
        {
            this.scroll = scroll;
            this.prefab = prefab;
            grid = scroll.content.GetComponent<GridLayoutGroup>();
            grid.enabled = false;
            if (scroll.content.TryGetComponent<ContentSizeFitter>(out var fitter)) fitter.enabled = false;
            scroll.onValueChanged.AddListener(_ => RefreshWindow());
        }

        internal void SetItems(IReadOnlyList<BuildingDefinition> choices, Action<ItemChoiceCard,BuildingDefinition> bindCard, string selection)
        {
            foreach (var card in pool) card.gameObject.SetActive(false);
            visible.Clear();
            inUse.Clear();
            items = choices;
            bind = bindCard;
            highlighted = selection;
            int columns = Mathf.Max(1,grid.constraintCount);
            int rows = (items.Count + columns - 1) / columns;
            float height = grid.padding.vertical + rows * grid.cellSize.y + Mathf.Max(0,rows-1) * grid.spacing.y;
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
            lastFirst = lastEnd = -1;
            RefreshWindow();
        }

        void RefreshWindow()
        {
            int columns = Mathf.Max(1,grid.constraintCount);
            float rowHeight = Mathf.Max(1,grid.cellSize.y + grid.spacing.y);
            int firstRow = Mathf.Max(0,Mathf.FloorToInt((scroll.content.anchoredPosition.y-grid.padding.top)/rowHeight) - 1);
            int rows = Mathf.CeilToInt(scroll.viewport.rect.height/rowHeight) + 3;
            int first = Mathf.Min(items.Count,firstRow*columns);
            int end = Mathf.Min(items.Count,(firstRow+rows)*columns);
            if (first == lastFirst && end == lastEnd) return;
            lastFirst = first;
            lastEnd = end;
            recycle.Clear();
            foreach (var entry in visible)
            {
                if (entry.Key >= first && entry.Key < end) continue;
                if (entry.Value.TryGetComponent<CatalogCardDrag>(out var drag) && drag.IsTracking) continue;
                entry.Value.gameObject.SetActive(false);
                inUse.Remove(entry.Value);
                recycle.Add(entry.Key);
            }
            foreach (var index in recycle) visible.Remove(index);
            for (int index = first; index < end; index++)
            {
                if (visible.ContainsKey(index)) continue;
                var card = TakeCard();
                var rect = (RectTransform)card.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
                rect.sizeDelta = grid.cellSize;
                rect.anchoredPosition = new Vector2(grid.padding.left+(index%columns)*(grid.cellSize.x+grid.spacing.x),
                    -grid.padding.top-(index/columns)*rowHeight);
                var definition = items[index];
                bind(card,definition);
                card.Highlight(definition.id == highlighted);
                card.gameObject.SetActive(true);
                visible.Add(index,card);
            }
        }

        ItemChoiceCard TakeCard()
        {
            foreach (var card in pool) if (inUse.Add(card)) return card;
            var created = UnityEngine.Object.Instantiate(prefab,scroll.content,false);
            pool.Add(created);
            inUse.Add(created);
            return created;
        }

        internal void Highlight(string id)
        {
            highlighted = id;
            foreach (var card in visible.Values) card.Highlight(card.Definition.id == id);
        }
    }
}
