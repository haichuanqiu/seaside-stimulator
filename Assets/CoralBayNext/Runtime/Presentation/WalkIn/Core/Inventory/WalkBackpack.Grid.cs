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

        Button Tile(RectTransform rt)
        {
            var bg=rt.gameObject.AddComponent<Image>();bg.color=Ink;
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

        Button CategoryButton(string title,float y,bool tools)
        {
            var rt=Box(title,sheet,12,y,82,41);
            var button=Tile(rt);
            Label(rt,title,0,0,82,41,17,Paper);
            button.onClick.AddListener(()=>{ toolsTab=tools; OpenBagGrid(); });
            return button;
        }

        void BuildBag()
        {
            sheet=(RectTransform)emptyHand.transform.parent;
            bagFont=handHint.font;
            hotbarHands = new Text[quickSlots.Length];
            for (int i = 0; i < quickSlots.Length; i++)
            {
                var label = Label(quickSlots[i].selection.transform.parent, "", 0, 0, 28, 18, 13, Paper);
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-2,-2);
                hotbarHands[i] = label;
            }
            var legacy=new GameObject("Original item templates",typeof(RectTransform));
            legacy.SetActive(false);
            foreach(var child in sheet.Cast<Transform>().ToArray()) child.SetParent(legacy.transform,false);
            legacy.transform.SetParent(sheet,false);
            sheet.sizeDelta=new Vector2(710,427);
            buildingTab=CategoryButton("建筑",58,false);
            toolTab=CategoryButton("工具",106,true);
            Label(sheet,"随身背包",20,12,126,36,24,Ink).alignment=TextAnchor.MiddleLeft;
            pageLabel=Label(sheet,"",551,17,55,30,15,Ink);
            prevPage=PageButton("‹",610,-1);nextPage=PageButton("›",651,1);
            for(int i=0;i<PageSize;i++)storage.Add(MakeCell("库存格",106+(i%Columns)*84,58+(i/Columns)*74,-1));
            instructions=Label(sheet,"",106,282,582,29,16,Ink);
            for(int i=0;i<quickSlots.Length;i++)beltCells.Add(MakeCell("快捷格 "+(i+1),188+i*84,316,i));
            Label(sheet,"E / Esc  合上背包",20,389,586,28,14,Ink);
            dragLabel=Label(sheet,"",0,0,100,26,16,Color.white);
            dragLabel.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-1);
            dragLabel.gameObject.SetActive(false);
            aim=Label(transform,"+",0,0,24,24,20,Color.white);
            var r=aim.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;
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

        void PaintGrid()
        {
            int pages=Mathf.Max(1,(choices.Count+PageSize-1)/PageSize);
            page=Mathf.Clamp(page,0,pages-1);pageLabel.text=(page+1)+" / "+pages;
            prevPage.interactable=page>0;nextPage.interactable=page+1<pages;
            for(int i=0;i<PageSize;i++){int n=page*PageSize+i;string key=n<choices.Count?choices[n]:null;
                Paint(storage[i],key,key!=null&&key==picked);storage[i].button.interactable=key!=null;}
            for (int i = 0; i < quickSlots.Length; i++)
            {
                var key = taskCamera && i == CameraSlot ? CameraKey :
                    quickSlots[i].item is IWalkInventoryInstance ? InstanceSlot+i : BeltKey(i);
                Paint(beltCells[i], key == "" ? null : key, i == selectedSlot || i == rightSlot);
                beltCells[i].hand.text = HandLabel(i == selectedSlot, i == rightSlot);
            }
            Describe(picked,out var name,out _);
            instructions.text=picked==null?"拖到快捷格分配物品；数字键选右手，Shift + 数字键选左手":name+"  ·  选择快捷格";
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
