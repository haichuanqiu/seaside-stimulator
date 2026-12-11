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
        const int Columns = 7, Rows = 3, PageSize = Columns*Rows;
        const string ToolPrefix = "@tool/", CameraKey = "@camera";
        IWalkConstruction builder;
        string picked;
        Text[] hotbarHands;
        int page;
        bool toolsTab;
        Button buildingTab, toolTab;
        readonly List<string> choices = new();
        readonly Dictionary<string,BuildingDefinition> catalogEntries = new();
        readonly List<Cell> storage = new(), beltCells = new();
        RectTransform sheet;
        Text dragLabel;
        Text instructions, pageLabel, aim;
        Font bagFont;
        Button prevPage, nextPage;
        static readonly Color Ink = new Color32(39,68,66,255), Paper = new Color32(250,238,209,255);
        sealed class Cell { public Button button; public Image image; public Text name, hand; public string key; }

        static string HandLabel(bool left, bool right) => left ? (right ? "左右" : "左") : (right ? "右" : "");

        RectTransform Box(string name, Transform parent, float x,float y,float w,float h)
        {
            var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);
            rt.anchoredPosition=new Vector2(x,-y);
            rt.sizeDelta=new Vector2(w,h);
            return rt;
        }

        Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color color)
        {
            var label=Box("Label",parent,x,y,w,h).gameObject.AddComponent<Text>();
            label.font=bagFont; label.text=value; label.color=color; label.fontSize=size;
            label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=size;
            label.alignment=TextAnchor.MiddleCenter;label.raycastTarget=false;
            return label;
        }

        static Sprite tilePlate;

        Button Tile(RectTransform rt)
        {
            var bg=rt.gameObject.AddComponent<Image>();bg.color=Ink;
            if (!tilePlate) tilePlate = Resources.Load<Sprite>("CoralBayNext/InteractionPlate");
            bg.sprite = tilePlate;
            bg.type = Image.Type.Sliced;
            var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=bg;return button;
        }

        Cell MakeCell(string name,float x,float y,int slot)
        {
            var rt=Box(name,sheet,x,y,78,68);
            var cell=new Cell{button=Tile(rt)};
            cell.image=Box("Icon",rt,19,5,40,38).gameObject.AddComponent<Image>();
            cell.image.preserveAspect=true;cell.image.raycastTarget=false;
            cell.name=Label(rt,"",3,45,72,20,13,Paper);
            if(slot>=0) { cell.hand=Label(rt,"",52,1,25,17,13,Paper); Label(rt,(slot+1).ToString(),3,1,14,17,13,Paper);cell.button.onClick.AddListener(()=>AssignBagSlot(slot)); }
            else
            {
                cell.button.onClick.AddListener(()=>{picked=cell.key;PaintGrid();});
                var drag=rt.gameObject.AddComponent<BagGridDrag>();
                drag.begin=e=>
                {
                    if(cell.key==null)return;
                    picked=cell.key;PaintGrid();dragLabel.text=cell.name.text;
                    dragLabel.gameObject.SetActive(true);MoveDragLabel(e);
                };
                drag.move=MoveDragLabel;
                drag.end=e=>
                {
                    dragLabel.gameObject.SetActive(false);
                    var target=e.pointerCurrentRaycast.gameObject;
                    int index=target?beltCells.FindIndex(b=>target.transform.IsChildOf(b.button.transform)):-1;
                    if(index>=0 && cell.key!=null)AssignBagSlot(index);
                };
            }
            return cell;
        }

        void MoveDragLabel(PointerEventData e)
        {
            if(RectTransformUtility.ScreenPointToWorldPointInRectangle(sheet,e.position,e.pressEventCamera,out var world))
                dragLabel.rectTransform.position=world;
        }

        Button PageButton(string caption,float x,int delta)
        {
            var rt=Box(caption,sheet,x,18,34,29);
            var b=Tile(rt);Label(rt,caption,0,0,34,29,16,Paper);
            b.onClick.AddListener(()=>{page+=delta;PaintGrid();});return b;
        }

        private Button CategoryButton(string title, float y, bool tools)
        {
            RectTransform rectTransform = Box(title, sheet, 24f, y, 50f, 41f);
            Button button = Tile(rectTransform);
            Label(rectTransform, title, 0f, 0f, 50f, 41f, 17, Paper);
            button.onClick.AddListener(delegate
            {
                toolsTab = tools;
                OpenBagGrid();
            });
            BuildActionIcon.Bind(button, tools ? BuildActionIcon.Action.Tools : BuildActionIcon.Action.House);
            return button;
        }

        private void BuildBag()
        {
            sheet = (RectTransform)emptyHand.transform.parent;
            bagFont = handHint.font;
            hotbarHands = new Text[quickSlots.Length];
            Vector2 vector;
            Vector2 anchorMin;
            for (int i = 0; i < quickSlots.Length; i++)
            {
                Text text = Label(quickSlots[i].selection.transform.parent, "", 0f, 0f, 28f, 18f, 13, Paper);
                RectTransform rectTransform = text.rectTransform;
                vector = (rectTransform.pivot = Vector2.one);
                anchorMin = (rectTransform.anchorMax = vector);
                rectTransform.anchorMin = anchorMin;
                rectTransform.anchoredPosition = new Vector2(-2f, -2f);
                hotbarHands[i] = text;
            }
            GameObject gameObject = new GameObject("Original item templates", typeof(RectTransform));
            gameObject.SetActive(false);
            Transform[] array = sheet.Cast<Transform>().ToArray();
            foreach (Transform transform in array)
            {
                transform.SetParent(gameObject.transform, false);
            }
            gameObject.transform.SetParent(sheet, false);
            sheet.sizeDelta = new Vector2(710f, 427f);
            buildingTab = CategoryButton("建筑", 58f, tools: false);
            toolTab = CategoryButton("工具", 106f, tools: true);
            Label(sheet, "随身背包", 20f, 12f, 126f, 36f, 24, Ink).alignment = TextAnchor.MiddleLeft;
            pageLabel = Label(sheet, "", 551f, 17f, 55f, 30f, 15, Ink);
            prevPage = PageButton("‹", 610f, -1);
            nextPage = PageButton("›", 651f, 1);
            for (int k = 0; k < 21; k++)
            {
                storage.Add(MakeCell("库存格", 106 + k % 7 * 84, 58 + k / 7 * 74, -1));
            }
            instructions = Label(sheet, "", 106f, 282f, 582f, 29f, 16, Ink);
            for (int l = 0; l < quickSlots.Length; l++)
            {
                beltCells.Add(MakeCell("快捷格 " + (l + 1), 188 + l * 84, 316f, l));
            }
            Label(sheet, "E / Esc 关闭", 20f, 389f, 586f, 28f, 14, Ink);
            dragLabel = Label(sheet, "", 0f, 0f, 100f, 26f, 16, Color.white);
            dragLabel.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            dragLabel.gameObject.SetActive(false);
            aim = Label(transform, "+", 0f, 0f, 24f, 24f, 20, Color.white);
            RectTransform rectTransform2 = aim.rectTransform;
            vector = (rectTransform2.pivot = new Vector2(0.5f, 0.5f));
            anchorMin = (rectTransform2.anchorMax = vector);
            rectTransform2.anchorMin = anchorMin;
            rectTransform2.anchoredPosition = Vector2.zero;
            aim.gameObject.SetActive(false);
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
            if(key==CameraKey){name="任务相机";icon=rightCamera.GetComponent<Image>().sprite;return;}
            if(key==""){name="空手";return;}
            if(key.StartsWith(ToolPrefix))
            {
                var slot=slots[int.Parse(key.Substring(ToolPrefix.Length))];
                name=slot.button.GetComponentInChildren<Text>(true)?.text ?? slot.item.name;icon=slot.icon;return;
            }
            if(catalogEntries.TryGetValue(key,out var d)){name=d.displayName;icon=d.icon;}
        }

        void Paint(Cell c,string key,bool selected)
        {
            c.key=key;Describe(key,out var name,out var icon);c.name.text=name;
            c.image.sprite=icon;c.image.enabled=icon;
            c.button.GetComponent<Image>().color=selected?new Color32(130,93,45,255):key==null?new Color32(189,185,161,255):Ink;
        }

        private void PaintGrid()
        {
            int num = Mathf.Max(1, (choices.Count + 21 - 1) / 21);
            page = Mathf.Clamp(page, 0, num - 1);
            pageLabel.text = page + 1 + " / " + num;
            prevPage.interactable = page > 0;
            nextPage.interactable = page + 1 < num;
            for (int i = 0; i < 21; i++)
            {
                int num2 = page * 21 + i;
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
            instructions.text = ((picked == null) ? "拖入快捷格 · 1–5 右手 · Shift + 1–5 左手" : (text3 + "  ·  选择快捷格"));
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
                else instructions.text="任务相机占用第 5 格，请选其他格";
                return;
            }
            if(picked==null){Close(); ToggleSlot(index, left); return;}
            if (!ReplaceBinding(index, picked))
            {
                instructions.text = "附近没有放下物品的空间";
                return;
            }
            EquipSlot(index, left);
            picked=null;
            PaintGrid();
        }
    }
}
