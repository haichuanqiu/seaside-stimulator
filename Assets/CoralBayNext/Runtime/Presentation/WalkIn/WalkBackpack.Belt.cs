using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        T NewSlotItem<T>(string name) where T : WalkHeldItem
        {
            var rect = Box(name, transform, 0, 0, 150, 150);
            rect.gameObject.SetActive(false);
            rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = new Vector2(115,110);
            return rect.gameObject.AddComponent<T>();
        }

        void AssignContent(int index, string key)
        {
            if (quickSlots[index].item is HeldBuildingPreset previous) Destroy(previous.gameObject);
            quickSlots[index].item = null;
            if (key.StartsWith(ToolPrefix) && int.TryParse(key.Substring(ToolPrefix.Length), out int tool)
                && tool >= 0 && tool < slots.Length)
                quickSlots[index].item = slots[tool].item;
            else if (key.Length > 0 && builder?.FindDefinition(key) is BuildingDefinition definition)
            {
                var held = NewSlotItem<HeldBuildingPreset>(definition.name);
                held.Bind(this, definition);
                quickSlots[index].item = held;
            }
        }

        string BeltKey(int index)
        {
            if (quickSlots[index].item is HeldBuildingPreset held) return held.Definition.id;
            int tool = System.Array.FindIndex(slots,s=>s.item && s.item==quickSlots[index].item);
            return tool < 0 ? "" : ToolPrefix+tool;
        }

        void RestoreBelt()
        {
            for (int i=0;i<quickSlots.Length;i++)
            {
                var pref=IslandSaveSlot.PreferenceKey("WalkBelt."+i);
                if (!PlayerPrefs.HasKey(pref)) continue;
                AssignContent(i, PlayerPrefs.GetString(pref));
            }
            SelectSlot(selectedSlot);
        }

        void AssignAndEquip(int index, string key, bool left)
        {
            bool keepLeftEmpty = key.Length == 0 && index == selectedSlot;
            bool keepRightEmpty = key.Length == 0 && index == rightSlot;
            if (index == selectedSlot) SelectSlot(-1);
            if (index == rightSlot) SetRight(-1);
            AssignContent(index, key);
            PlayerPrefs.SetString(IslandSaveSlot.PreferenceKey("WalkBelt." + index), key);
            PlayerPrefs.Save();
            if (keepLeftEmpty) SelectSlot(index);
            if (keepRightEmpty) SetRight(index);
            EquipSlot(index, left);
        }

        void ToggleSlot(int index, bool left)
        {
            int current = left ? selectedSlot : rightSlot;
            EquipSlot(current == index ? -1 : index, left);
        }

        void EquipSlot(int index, bool left)
        {
            if (left) SelectSlot(index);
            else SetRight(index);
        }
    }
}
