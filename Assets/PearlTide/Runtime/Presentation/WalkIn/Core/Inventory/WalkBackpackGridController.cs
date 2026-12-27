using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class WalkBackpackGridController
    {
        readonly WalkBackpack _owner;
        internal WalkBackpackGridController(WalkBackpack _owner) => this._owner = _owner;

        string picked;
        int page;
        bool toolsTab;

        internal void BindGrid()
        {
            foreach (var label in _owner.sheet.GetComponentsInChildren<Text>(true)) label.font = _owner.handHint.font;
            foreach (var label in _owner.hotbarHands) label.font = _owner.handHint.font;
            _owner.aim.font = _owner.handHint.font;
            _owner.prevPage.onClick.AddListener(() => { page--; PaintGrid(); });
            _owner.nextPage.onClick.AddListener(() => { page++; PaintGrid(); });
            _owner.buildingTab.onClick.AddListener(() => { toolsTab = false; OpenBagGrid(); });
            _owner.toolTab.onClick.AddListener(() => { toolsTab = true; OpenBagGrid(); });
            for (int i = 0; i < _owner.beltCells.Count; i++)
            {
                int slot = i;
                _owner.beltCells[i].button.onClick.AddListener(() => AssignBagSlot(slot));
            }
            foreach (var cell in _owner.storage)
            {
                cell.button.onClick.AddListener(() => { picked = cell.key; PaintGrid(); });
                var drag = cell.button.GetComponent<BagGridDrag>();
                drag.begin = e =>
                {
                    if (cell.key == null) return;
                    picked = cell.key;
                    PaintGrid();
                    _owner.dragLabel.text = cell.name.text;
                    _owner.dragLabel.gameObject.SetActive(true);
                    MoveDragLabel(e);
                };
                drag.move = MoveDragLabel;
                drag.end = e =>
                {
                    _owner.dragLabel.gameObject.SetActive(false);
                    var target = e.pointerCurrentRaycast.gameObject;
                    int index = target ? _owner.beltCells.FindIndex(b => target.transform.IsChildOf(b.button.transform)) : -1;
                    if (index >= 0 && cell.key != null) AssignBagSlot(index);
                };
            }
        }

        void MoveDragLabel(PointerEventData e)
        {
            if(RectTransformUtility.ScreenPointToWorldPointInRectangle(_owner.sheet,e.position,e.pressEventCamera,out var world))
                _owner.dragLabel.rectTransform.position=world;
        }

        internal void OpenBagGrid()
        {
            if(!_owner.sheet)return;
            _owner.dragLabel.gameObject.SetActive(false);
            _owner.aim.gameObject.SetActive(_owner.activityAim);
            picked=null;page=0;_owner.choices.Clear();_owner.catalogEntries.Clear();
            if(_owner.builder != null)foreach(var def in _owner.builder.BackpackCatalog)_owner.catalogEntries[def.id]=def;
            _owner.buildingTab.image.color=toolsTab?WalkBackpack.Ink:new Color32(130,93,45,255);
            _owner.toolTab.image.color=toolsTab?new Color32(130,93,45,255):WalkBackpack.Ink;
            if (toolsTab)
            {
                for(int i=0;i<_owner.slots.Length;i++)if(_owner.slots[i].item)_owner.choices.Add(WalkBackpack.ToolPrefix+i);
                if(_owner.taskCamera)_owner.choices.Add(WalkBackpack.CameraKey);
                _owner.choices.Add("");
            }
            else _owner.choices.AddRange(_owner.catalogEntries.Keys);
            PaintGrid();
        }

        void Describe(string key,out string name,out Sprite icon)
        {
            icon=null;name="";
            if(key==null)return;
            if (key.StartsWith(WalkBackpack.InstanceSlot))
            {
                int index = int.Parse(key.Substring(WalkBackpack.InstanceSlot.Length));
                var item = _owner.quickSlots[index].item;
                if (item is IWalkInventoryInstance instance)
                {
                    name = instance.InventoryName;
                    icon = item.ShortcutIcon(null);
                }
                return;
            }
            if(key==WalkBackpack.CameraKey){name=GameText.Get("WalkBackpack.Grid.Describe");icon=_owner.rightCamera.GetComponent<Image>().sprite;return;}
            if(key==""){name=GameText.Get("WalkBackpack.Grid.Describe.2");return;}
            if(key.StartsWith(WalkBackpack.ToolPrefix))
            {
                var slot=_owner.slots[int.Parse(key.Substring(WalkBackpack.ToolPrefix.Length))];
                name=slot.displayName;icon=slot.icon;return;
            }
            if(_owner.catalogEntries.TryGetValue(key,out var d)){name=d.displayName;icon=d.icon;}
        }

        void Paint(WalkBackpack.Cell c,string key,bool selected)
        {
            c.key=key;Describe(key,out var name,out var icon);c.name.text=name;
            c.image.sprite=icon;c.image.enabled=icon;
            c.button.image.color=selected?new Color32(130,93,45,255):key==null?new Color32(189,185,161,255):WalkBackpack.Ink;
        }

        private void PaintGrid()
        {
            int num = Mathf.Max(1, (_owner.choices.Count + _owner.storage.Count - 1) / _owner.storage.Count);
            page = Mathf.Clamp(page, 0, num - 1);
            _owner.pageLabel.text = page + 1 + " / " + num;
            _owner.prevPage.interactable = page > 0;
            _owner.nextPage.interactable = page + 1 < num;
            for (int i = 0; i < _owner.storage.Count; i++)
            {
                int num2 = page * _owner.storage.Count + i;
                string text = ((num2 < _owner.choices.Count) ? _owner.choices[num2] : null);
                Paint(_owner.storage[i], text, text != null && text == picked);
                _owner.storage[i].button.interactable = text != null;
            }
            for (int j = 0; j < _owner.quickSlots.Length; j++)
            {
                string text2 = (((bool)_owner.taskCamera && j == _owner.CameraSlot) ? "@camera" : ((_owner.quickSlots[j].item is IWalkInventoryInstance) ? ("@held-instance/" + j) : _owner.BeltFeature.BeltKey(j)));
                Paint(_owner.beltCells[j], (text2 == "") ? null : text2, j == _owner.selectedSlot || j == _owner.rightSlot);
                _owner.beltCells[j].hand.text = WalkBackpack.HandLabel(j == _owner.selectedSlot, j == _owner.rightSlot);
            }
            Describe(picked, out var text3, out var _);
            _owner.instructions.text = ((picked == null) ? GameText.Get("WalkBackpack.Grid.PaintGrid") : (text3 + GameText.Get("WalkBackpack.Grid.PaintGrid.2")));
        }

        internal void AssignBagSlot(int index, bool left = false)
        {
            if(picked==WalkBackpack.CameraKey || _owner.taskCamera && index==_owner.CameraSlot)
            {
                if (!left && (picked==WalkBackpack.CameraKey || picked==null))
                {
                    _owner.Close();
                    if (picked==null) _owner.BeltFeature.ToggleSlot(_owner.CameraSlot, false);
                    else _owner.SetRight(_owner.CameraSlot);
                }
                else _owner.instructions.text=GameText.Get("WalkBackpack.Grid.AssignBagSlot");
                return;
            }
            if(picked==null){_owner.Close(); _owner.BeltFeature.ToggleSlot(index, left); return;}
            if (!_owner.BeltFeature.ReplaceBinding(index, picked))
            {
                _owner.instructions.text = GameText.Get("WalkBackpack.Grid.AssignBagSlot.2");
                return;
            }
            _owner.BeltFeature.EquipSlot(index, left);
            picked=null;
            PaintGrid();
        }
    }
}
