using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class WalkBackpackBeltController
    {
        readonly WalkBackpack _owner;
        internal WalkBackpackBeltController(WalkBackpack _owner) => this._owner = _owner;

        internal T NewSlotItem<T>(string name) where T : WalkHeldItem
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(_owner.transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.sizeDelta = new Vector2(150, 150);
            rect.gameObject.SetActive(false);
            rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = new Vector2(115,110);
            return rect.gameObject.AddComponent<T>();
        }

        void AssignContent(int index, string key)
        {
            if (_owner.quickSlots[index].item is HeldBuildingPreset previous) WalkBackpack.Destroy(previous.gameObject);
            _owner.quickSlots[index].item = null;
            if (key.StartsWith(WalkBackpack.ToolPrefix) && int.TryParse(key.Substring(WalkBackpack.ToolPrefix.Length), out int tool)
                && tool >= 0 && tool < _owner.slots.Length)
                _owner.quickSlots[index].item = _owner.slots[tool].item;
            else if (key.Length > 0 && _owner.builder?.FindDefinition(key) is BuildingDefinition definition)
            {
                var held = NewSlotItem<HeldBuildingPreset>(definition.name);
                held.Bind(_owner, definition);
                _owner.quickSlots[index].item = held;
            }
        }

        internal string BeltKey(int index)
        {
            if (_owner.quickSlots[index].item is HeldBuildingPreset held) return held.Definition.id;
            int tool = System.Array.FindIndex(_owner.slots,s=>s.item && s.item==_owner.quickSlots[index].item);
            return tool < 0 ? "" : WalkBackpack.ToolPrefix+tool;
        }

        internal void RestoreBelt()
        {
            for (int i=0;i<_owner.quickSlots.Length;i++)
            {
                var pref=IslandSaveSlot.PreferenceKey("WalkBelt."+i);
                if (!PlayerPrefs.HasKey(pref)) continue;
                AssignContent(i, PlayerPrefs.GetString(pref));
            }
            _owner.SelectSlot(_owner.selectedSlot);
        }

        internal bool ReplaceBinding(int index, string key)
        {
            var previous = _owner.quickSlots[index].item;
            if (previous is IWalkInventoryInstance instance)
            {
                int spare = _owner.FindEmptyQuickSlot();
                if (spare < 0 && !instance.TryReleaseFromInventory()) return false;
                if (_owner.selectedSlot == index || (spare >= 0 && _owner.selectedSlot == spare)) _owner.SelectSlot(-1);
                if (_owner.rightSlot == index || (spare >= 0 && _owner.rightSlot == spare)) _owner.SetRight(-1);
                _owner.quickSlots[index].item = null;
                if (spare >= 0) _owner.quickSlots[spare].item = previous;
                else WalkBackpack.Destroy(previous.gameObject);
            }
            if (index == _owner.selectedSlot) _owner.SelectSlot(-1);
            if (index == _owner.rightSlot) _owner.SetRight(-1);
            AssignContent(index, key);
            PlayerPrefs.SetString(IslandSaveSlot.PreferenceKey("WalkBelt." + index), key);
            PlayerPrefs.Save();
            _owner.RefreshSlots();
            return true;
        }

        internal void ToggleSlot(int index, bool left)
        {
            int current = left ? _owner.selectedSlot : _owner.rightSlot;
            EquipSlot(current == index ? -1 : index, left);
        }

        internal void EquipSlot(int index, bool left)
        {
            if (left) _owner.SelectSlot(index);
            else _owner.SetRight(index);
        }
    }
}
