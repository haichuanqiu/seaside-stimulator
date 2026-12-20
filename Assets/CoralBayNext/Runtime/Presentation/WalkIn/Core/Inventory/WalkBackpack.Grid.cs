using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class WalkBackpack
    {
        const string ToolPrefix = "@tool/", CameraKey = "@camera";
        IWalkConstruction builder;
        string picked;
        [SerializeField] Text[] hotbarHands;
        int page;
        bool toolsTab;
        [SerializeField] Button buildingTab, toolTab;
        readonly List<string> choices = new();
        readonly Dictionary<string,BuildingDefinition> catalogEntries = new();
        [SerializeField] List<Cell> storage = new(), beltCells = new();
        [SerializeField] RectTransform sheet;
        [SerializeField] Text dragLabel;
        [SerializeField] Text instructions, pageLabel, aim;
        [SerializeField] Button prevPage, nextPage;
        static readonly Color Ink = new Color32(39,68,66,255);
        [Serializable]
        sealed class Cell
        {
            public Button button;
            public Image image;
            public Text name, hand;
            [NonSerialized] public string key;
        }

        static string HandLabel(bool left, bool right) => left ? (right ? GameText.Get("WalkBackpack.Grid.HandLabel") : GameText.Get("WalkBackpack.Grid.HandLabel.2")) : (right ? GameText.Get("WalkBackpack.Grid.HandLabel.3") : "");

        void BindGrid()
        {
            foreach (var label in sheet.GetComponentsInChildren<Text>(true)) label.font = handHint.font;
            foreach (var label in hotbarHands) label.font = handHint.font;
            aim.font = handHint.font;
            prevPage.onClick.AddListener(() => { page--; PaintGrid(); });
            nextPage.onClick.AddListener(() => { page++; PaintGrid(); });
            buildingTab.onClick.AddListener(() => { toolsTab = false; OpenBagGrid(); });
            toolTab.onClick.AddListener(() => { toolsTab = true; OpenBagGrid(); });
            for (int i = 0; i < beltCells.Count; i++)
            {
                int slot = i;
                beltCells[i].button.onClick.AddListener(() => AssignBagSlot(slot));
            }
            foreach (var cell in storage)
            {
                cell.button.onClick.AddListener(() => { picked = cell.key; PaintGrid(); });
                var drag = cell.button.GetComponent<BagGridDrag>();
                drag.begin = e =>
                {
                    if (cell.key == null) return;
                    picked = cell.key;
                    PaintGrid();
                    dragLabel.text = cell.name.text;
                    dragLabel.gameObject.SetActive(true);
                    MoveDragLabel(e);
                };
                drag.move = MoveDragLabel;
                drag.end = e =>
                {
                    dragLabel.gameObject.SetActive(false);
                    var target = e.pointerCurrentRaycast.gameObject;
                    int index = target ? beltCells.FindIndex(b => target.transform.IsChildOf(b.button.transform)) : -1;
                    if (index >= 0 && cell.key != null) AssignBagSlot(index);
                };
            }
        }

        void MoveDragLabel(PointerEventData e)
        {
            if(RectTransformUtility.ScreenPointToWorldPointInRectangle(sheet,e.position,e.pressEventCamera,out var world))
                dragLabel.rectTransform.position=world;
        }

        void OpenBagGrid()
        {
            if(!sheet)return;
            dragLabel.gameObject.SetActive(false);
            aim.gameObject.SetActive(activityAim);
            picked=null;page=0;choices.Clear();catalogEntries.Clear();
            if(builder != null)foreach(var def in builder.BackpackCatalog)catalogEntries[def.id]=def;
            buildingTab.image.color=toolsTab?Ink:new Color32(130,93,45,255);
            toolTab.image.color=toolsTab?new Color32(130,93,45,255):Ink;
            if (toolsTab)
            {
                for(int i=0;i<slots.Length;i++)if(slots[i].item)choices.Add(ToolPrefix+i);
                if(taskCamera)choices.Add(CameraKey);
                choices.Add("");
            }
            else choices.AddRange(catalogEntries.Keys);
            PaintGrid();
        }

        const string InstanceSlot = "@held-instance/";

        void Describe(string key,out string name,out Sprite icon)
        {
            icon=null;name="";
            if(key==null)return;
            if (key.StartsWith(InstanceSlot))
            {
                int index = int.Parse(key.Substring(InstanceSlot.Length));
                var item = quickSlots[index].item;
                if (item is IWalkInventoryInstance instance)
                {
                    name = instance.InventoryName;
                    icon = item.ShortcutIcon(null);
                }
                return;
            }
            if(key==CameraKey){name=GameText.Get("WalkBackpack.Grid.Describe");icon=rightCamera.GetComponent<Image>().sprite;return;}
            if(key==""){name=GameText.Get("WalkBackpack.Grid.Describe.2");return;}
            if(key.StartsWith(ToolPrefix))
            {
                var slot=slots[int.Parse(key.Substring(ToolPrefix.Length))];
                name=slot.displayName;icon=slot.icon;return;
            }
            if(catalogEntries.TryGetValue(key,out var d)){name=d.displayName;icon=d.icon;}
        }

        void Paint(Cell c,string key,bool selected)
        {
            c.key=key;Describe(key,out var name,out var icon);c.name.text=name;
            c.image.sprite=icon;c.image.enabled=icon;
            c.button.image.color=selected?new Color32(130,93,45,255):key==null?new Color32(189,185,161,255):Ink;
        }

        private void PaintGrid()
        {
            int num = Mathf.Max(1, (choices.Count + storage.Count - 1) / storage.Count);
            page = Mathf.Clamp(page, 0, num - 1);
            pageLabel.text = page + 1 + " / " + num;
            prevPage.interactable = page > 0;
            nextPage.interactable = page + 1 < num;
            for (int i = 0; i < storage.Count; i++)
            {
                int num2 = page * storage.Count + i;
                string text = ((num2 < choices.Count) ? choices[num2] : null);
                Paint(storage[i], text, text != null && text == picked);
                storage[i].button.interactable = text != null;
            }
            for (int j = 0; j < quickSlots.Length; j++)
            {
                string text2 = (((bool)taskCamera && j == CameraSlot) ? "@camera" : ((quickSlots[j].item is IWalkInventoryInstance) ? ("@held-instance/" + j) : BeltKey(j)));
                Paint(beltCells[j], (text2 == "") ? null : text2, j == selectedSlot || j == rightSlot);
                beltCells[j].hand.text = HandLabel(j == selectedSlot, j == rightSlot);
            }
            Describe(picked, out var text3, out var _);
            instructions.text = ((picked == null) ? GameText.Get("WalkBackpack.Grid.PaintGrid") : (text3 + GameText.Get("WalkBackpack.Grid.PaintGrid.2")));
        }

        void AssignBagSlot(int index, bool left = false)
        {
            if(picked==CameraKey || taskCamera && index==CameraSlot)
            {
                if (!left && (picked==CameraKey || picked==null))
                {
                    Close();
                    if (picked==null) ToggleSlot(CameraSlot, false);
                    else SetRight(CameraSlot);
                }
                else instructions.text=GameText.Get("WalkBackpack.Grid.AssignBagSlot");
                return;
            }
            if(picked==null){Close(); ToggleSlot(index, left); return;}
            if (!ReplaceBinding(index, picked))
            {
                instructions.text = GameText.Get("WalkBackpack.Grid.AssignBagSlot.2");
                return;
            }
            EquipSlot(index, left);
            picked=null;
            PaintGrid();
        }
    }
}
