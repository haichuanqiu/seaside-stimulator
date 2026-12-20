using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        T NewSlotItem<T>(string name) where T : WalkHeldItem
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.sizeDelta = new Vector2(150, 150);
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

        public enum Hand { Left, Right }
        public int QuickSlotCount => quickSlots.Length;
        public bool CanClearQuickSlot(int index) => Available && index >= 0 && index < QuickSlotCount &&
            !(taskCamera && index == CameraSlot);

        public int FindEmptyQuickSlot()
        {
            if (rightSlot >= 0 && !ItemAt(rightSlot)) return rightSlot;
            for (int i = 0; i < QuickSlotCount; i++)
                if (!ItemAt(i)) return i;
            return -1;
        }

        // Slot indices are zero-based. A failed release leaves both the item and its binding intact.
        public bool TryClearQuickSlot(int index)
        {
            if (!CanClearQuickSlot(index)) return false;
            return ReplaceBinding(index, "");
        }

        public bool TrySelectQuickSlot(int index, Hand hand)
        {
            if (!Available || index < 0 || index >= QuickSlotCount ||
                (hand == Hand.Left && taskCamera && index == CameraSlot)) return false;
            EquipSlot(index, hand == Hand.Left);
            return true;
        }

        public void UnequipHand(Hand hand) => EquipSlot(-1, hand == Hand.Left);
        public bool HandUses(Hand hand, HandAction action)
        {
            var item = hand == Hand.Left ? equipped : rightItem;
            return item && (item.Actions & action) != 0;
        }

        bool ReplaceBinding(int index, string key)
        {
            var previous = quickSlots[index].item;
            if (previous is IWalkInventoryInstance instance)
            {
                int spare = FindEmptyQuickSlot();
                if (spare < 0 && !instance.TryReleaseFromInventory()) return false;
                if (selectedSlot == index || (spare >= 0 && selectedSlot == spare)) SelectSlot(-1);
                if (rightSlot == index || (spare >= 0 && rightSlot == spare)) SetRight(-1);
                quickSlots[index].item = null;
                if (spare >= 0) quickSlots[spare].item = previous;
                else Destroy(previous.gameObject);
            }
            if (index == selectedSlot) SelectSlot(-1);
            if (index == rightSlot) SetRight(-1);
            AssignContent(index, key);
            PlayerPrefs.SetString(IslandSaveSlot.PreferenceKey("WalkBelt." + index), key);
            PlayerPrefs.Save();
            RefreshSlots();
            return true;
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
