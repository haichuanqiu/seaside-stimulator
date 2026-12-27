using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal readonly struct GalleryEntry
    {
        public readonly BuildingDefinition Item;
        public readonly bool IsDinnerPlan;
        public readonly WorkshopForm Form;
        public string FilterKey => IsDinnerPlan ? "restaurant-table" : Item.id;
        public GalleryEntry(BuildingDefinition item, bool dinnerPlan = false,WorkshopForm form=WorkshopForm.Default)
        {
            Item = item;
            IsDinnerPlan = dinnerPlan;
            Form=form;
        }
    }

    internal interface IWorkshopGallery
    {
        IEnumerable<GalleryEntry> Items(WorkshopCatalog.Category category, HouseFloorNode floor);
        void BindDrag(Button tile, ScrollRect scroll, GalleryEntry entry, bool replacing);
        void Select(GalleryEntry entry, bool replace);
        void Dispatch(System.Action action);
    }

    internal sealed class BuildGalleryController
    {
        const int VisibleTiles = 10;
        const float TileWidth = 144f;
        readonly IWorkshopGallery workshop;
        readonly List<GalleryEntry> offers = new();
        public bool IsReplacing { get; private set; }
        float? slideTarget;
        float StripLimit => Mathf.Max(0, offers.Count - VisibleTiles) * TileWidth;
        int tab;
        Button[] filters;
        readonly List<int> visibleFilters=new();
        int filter;
        PortView ui;
        WorkshopCatalog catalog;
        Vector2 leftPosition,rightPosition;
        Vector2 traySize, trayPosition, viewportSize, viewportPosition;
        Vector3 viewportScale;
        const float GoodsCenter=130;
        static readonly Vector2 SideTray=new(1552,206);

        internal BuildGalleryController(IWorkshopGallery workshop) => this.workshop = workshop;

        internal void ShowReplacements(BuildingDefinition[] variants)
        {
            if (!IsReplacing)
            {
                var original = (RectTransform)ui.gallery.transform;
                traySize = original.sizeDelta;
                trayPosition = original.anchoredPosition;
                viewportScale=ui.itemScroll.viewport.localScale;
                viewportSize = ui.itemScroll.viewport.sizeDelta;
                viewportPosition = ui.itemScroll.viewport.anchoredPosition;
            }
            IsReplacing = true;
            offers.Clear();
            foreach (var variant in variants) offers.Add(new GalleryEntry(variant));
            slideTarget=null;
            ui.itemScroll.StopMovement();
            ui.gallery.SetActive(true);
            foreach(var button in ui.categories)button.gameObject.SetActive(false);
            foreach(var button in filters)button.gameObject.SetActive(false);
            bool overflow=variants.Length>VisibleTiles;
            ui.slideLeft.gameObject.SetActive(overflow);
            ui.slideRight.gameObject.SetActive(overflow);
            PositionArrows(false);
            var tray=(RectTransform)ui.gallery.transform;
            float width=TileWidth*Mathf.Min(VisibleTiles,variants.Length);
            tray.sizeDelta=new Vector2(width+40,overflow?194:144);
            tray.anchoredPosition=new Vector2(0,overflow?82:64);
            var viewport=ui.itemScroll.viewport;
            viewport.localScale=Vector3.one;
            viewport.sizeDelta=new Vector2(width,124);
            viewport.anchoredPosition=new Vector2(0,overflow?-27:0);
            ui.itemScroll.content.sizeDelta=new Vector2(variants.Length*TileWidth,124);
            ui.itemScroll.content.anchoredPosition=Vector2.zero;
            RefreshStrip(true);
        }

        internal void CloseReplacements()
        {
            if (!IsReplacing) return;
            ui.gallery.SetActive(false);
            ui.itemScroll.StopMovement();
            slideTarget=null;
            foreach(var button in ui.categories)button.gameObject.SetActive(true);
            ui.slideLeft.gameObject.SetActive(true);
            ui.slideRight.gameObject.SetActive(true);
            var tray=(RectTransform)ui.gallery.transform;
            PositionArrows(true);
            ui.itemScroll.viewport.localScale=viewportScale;
            tray.sizeDelta = traySize;
            tray.anchoredPosition = trayPosition;
            ui.itemScroll.viewport.sizeDelta = viewportSize;
            ui.itemScroll.viewport.anchoredPosition = viewportPosition;
            IsReplacing = false;
            offers.Clear();
        }

        void PositionArrows(bool side)
        {
            ((RectTransform)ui.slideLeft.transform).anchoredPosition=side?new Vector2(GoodsCenter-594,59):leftPosition;
            ((RectTransform)ui.slideRight.transform).anchoredPosition=side?new Vector2(GoodsCenter+594,59):rightPosition;
        }

        void ArrangeTray()
        {
            var tray=(RectTransform)ui.gallery.transform;
            tray.sizeDelta=SideTray;
            tray.anchoredPosition=new Vector2(0,111);
            var viewport=ui.itemScroll.viewport;
            viewport.anchoredPosition=new Vector2(GoodsCenter,visibleFilters.Count==0?0:-28);
            viewport.localScale=Vector3.one*(1260f/(TileWidth*VisibleTiles));
            PositionArrows(true);
        }

        void ArrangeCategory(RectTransform rect,int index,int count)
        {
            int rows=(count+1)/2;
            bool span=index==count-1 && count%2==1;
            rect.sizeDelta=new Vector2(span?232:112,42);
            rect.anchoredPosition=new Vector2(-640+(span?0:index%2==0?-60:60),((rows-1)*.5f-index/2)*48);
        }

        int firstKey,firstTile;
        internal int StripVersion {get;private set;}
        float scrollOffset;
        internal void BindGallery(PortView view, WorkshopCatalog source)
        {
            if (ui == view) return;
            ui = view;
            catalog = source;
            if (!ui.itemScroll) return;
            if (!catalog || catalog.categories == null || catalog.categories.Length != ui.categories.Length)
                throw new System.InvalidOperationException("建造图册分类和 PortView 按钮数不一致");
            leftPosition=((RectTransform)ui.slideLeft.transform).anchoredPosition;
            rightPosition=((RectTransform)ui.slideRight.transform).anchoredPosition;
            int count=1;
            foreach(var category in catalog.categories)
                count=Mathf.Max(count,1+(category.filters?.Length??0));
            filters=new Button[count];
            for(int i=0;i<count;i++)
            {
                int index=i;
                var b=Object.Instantiate(catalog.filterPrefab,ui.gallery.transform,false).GetComponent<Button>();
                filters[i]=b;
                b.gameObject.SetActive(false);
                b.onClick.AddListener(()=>workshop.Dispatch(()=>{
                    filter=index;scrollOffset=0;slideTarget=null;
                }));
            }
            for(int i=0;i<ui.categories.Length;i++)
            {
                int n=i;
                ui.categories[i].onClick.AddListener(()=>{
                    workshop.Dispatch(()=>{tab=n;filter=0;scrollOffset=0;slideTarget=null;});
                });
            }
            for(int i=0;i<ui.goods.Length;i++)
            {
                int slot=i;
                ui.goods[i].onClick.AddListener(()=>PickTile(firstTile+slot));
            }
            ui.slideLeft.onClick.AddListener(()=>SlideBy(-1));
            ui.slideRight.onClick.AddListener(()=>SlideBy(1));
            ui.itemScroll.onValueChanged.AddListener(_=>RefreshStrip());
        }
        void PickTile(int index)
        {
            if(!ui.gallery.activeInHierarchy || index<0 || index>=offers.Count)return;
            var entry=offers[index];
            workshop.Dispatch(() => workshop.Select(entry, IsReplacing));
        }

        void SlideBy(int step)
        {
            var scroll=ui.itemScroll;
            scroll.StopMovement();
            float start=slideTarget ?? -scroll.content.anchoredPosition.x;
            slideTarget=Mathf.Clamp((Mathf.Round(start/TileWidth)+step)*TileWidth,0,StripLimit);
        }
        internal bool HandleGalleryKeys(Keyboard keyboard, bool inputFocused)
        {
            if(!ui || !ui.itemScroll || !ui.gallery.activeInHierarchy)return false;
            var scroll=ui.itemScroll;
            if(IslandPointer.current!=null && (IslandPointer.current.leftButton.isPressed || IslandPointer.current.scroll.ReadValue()!=Vector2.zero))
                slideTarget=null;
            if(slideTarget is float goal)
            {
                float x=Mathf.MoveTowards(-scroll.content.anchoredPosition.x,goal,Time.unscaledDeltaTime*1350);
                scroll.content.anchoredPosition=new Vector2(-x,0);
                RefreshStrip();
                if(x==goal)slideTarget=null;
            }
            if(keyboard==null || keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed || keyboard.shiftKey.isPressed ||
               keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed || IslandPointer.current?.leftButton.isPressed==true ||
               inputFocused)return false;
            if(keyboard.leftArrowKey.wasPressedThisFrame){SlideBy(-1);return true;}
            if(keyboard.rightArrowKey.wasPressedThisFrame){SlideBy(1);return true;}
            for(int i=0;i<VisibleTiles;i++)
            {
                if(!keyboard[i==9?Key.Digit0:Key.Digit1+i].wasPressedThisFrame &&
                   !keyboard[i==9?Key.Numpad0:Key.Numpad1+i].wasPressedThisFrame)continue;
                PickTile(firstKey+i);
                return true;
            }
            return false;
        }
        internal void RefreshStrip(bool force=false)
        {
            float offset=Mathf.Clamp(-ui.itemScroll.content.anchoredPosition.x,0,StripLimit);
            if(!IsReplacing)scrollOffset=offset;
            ui.slideLeft.interactable=offset>.1f;
            ui.slideRight.interactable=offset<StripLimit-.1f;
            int start=Mathf.FloorToInt(offset/TileWidth);
            int keyStart=Mathf.RoundToInt(offset/TileWidth);
            if(!force && firstTile==start && firstKey==keyStart)return;
            StripVersion++;
            firstTile=start;firstKey=keyStart;
            for(int i=0;i<ui.goods.Length;i++)
            {
                int n=start+i;
                var tile=ui.goods[i];
                tile.gameObject.SetActive(n<offers.Count);
                if(n>=offers.Count)continue;
                ((RectTransform)tile.transform).anchoredPosition=new Vector2((n+.5f)*TileWidth,0);
                var entry = offers[n];
                    workshop.BindDrag(tile,ui.itemScroll,entry,IsReplacing);
                    ui.thumbnails[i].sprite = entry.Item ? entry.Item.icon : null;
                    ui.captions[i].text = entry.IsDinnerPlan ? GameText.Get("item.lesson-supper") : WorkshopForms.Label(entry.Form) ?? entry.Item.displayName;
                int key=n-keyStart;
                ui.itemKeys[i].transform.parent.gameObject.SetActive(key>=0 && key<VisibleTiles);
                ui.itemKeys[i].text=((key+1)%10).ToString();
            }
        }
        // Read only. The player can take any order, use "All", or change tabs mid-lesson.
        internal Button Locate(string id,out string instruction)
        {
            instruction=null;
            if(IsReplacing)return null;
            var groups=catalog.categories;
            for(int i=0;i<groups.Length;i++)
            {
                var group=groups[i];
                if(group.islandItems==null || System.Array.IndexOf(group.islandItems,id)<0)continue;
                if(tab!=i)
                {
                    instruction="左侧选择「"+group.islandLabel+"」";
                    return ui.categories[i];
                }
                foreach(int index in visibleFilters)
                {
                    if(index==0 || index==filter)continue;
                    var sub=group.filters[index-1];
                    if(System.Array.IndexOf(sub.items,id)<0)continue;
                    instruction="选择「"+sub.label+"」分类";
                    return filters[index];
                }
                for(int n=0;n<offers.Count;n++)
                {
                    if(!offers[n].Item || offers[n].Item.id!=id)continue;
                    if(n<firstKey || n>=firstKey+VisibleTiles)
                    {
                        instruction="滑动物品栏";
                        return n<firstKey?ui.slideLeft:ui.slideRight;
                    }
                    instruction="选择「"+offers[n].Item.displayName+"」";
                    return ui.goods[n-firstTile];
                }
                break;
            }
            return null;
        }

        internal void ShowGallery(HouseFloorNode floor=null)
        {
            CloseReplacements();
            ui.gallery.SetActive(true);
            offers.Clear();
            var categories = catalog.categories;
            for (int i=categories.Length;i<ui.categories.Length;i++) ui.categories[i].gameObject.SetActive(false);
            int category = tab;
            int first=-1, count=0;
            for(int i=0;i<categories.Length;i++)
            {
                bool hasItems=workshop.Items(categories[i],floor).Any();
                ui.categories[i].gameObject.SetActive(hasItems);
                if(!hasItems)continue;
                if(first<0)first=i;
                count++;
            }
            if(!ui.categories[category].gameObject.activeSelf)
            {
                category=Mathf.Max(0,first);
                tab=category;filter=0;scrollOffset=0;
            }
            var group=categories[category];
            var entries=workshop.Items(group,floor).ToArray();
            visibleFilters.Clear();
            if(group.filters==null)filter=0;
            else
            {
                visibleFilters.Add(0);
                for(int i=0;i<group.filters.Length;i++)
                {
                    var keys=group.filters[i].items;
                    if(entries.Any(e=>System.Array.IndexOf(keys,e.FilterKey)>=0))
                        visibleFilters.Add(i+1);
                }
                if(visibleFilters.Count<=2)visibleFilters.Clear();
                if(!visibleFilters.Contains(filter))filter=0;
            }
            var subset=filter>0 ? group.filters[filter-1] : null;
            foreach(var entry in entries)
            {
                var key=entry.FilterKey;
                if(subset!=null && System.Array.IndexOf(subset.items,key)<0)continue;
                if(key==SunkenTerrace.DeckId && (subset==null || subset.sunkenForms))
                {
                    foreach(var form in WorkshopForms.Courts)offers.Add(new GalleryEntry(entry.Item,form:form));
                    if(subset!=null)continue;
                }
                offers.Add(entry);
                if(key=="water-slide")
                {
                    foreach(var form in WorkshopForms.Slides)offers.Add(new GalleryEntry(entry.Item,form:form));
                }
            }
            int visible=visibleFilters.Count;
            ArrangeTray();
            float spacing=Mathf.Min(172f,1080f/Mathf.Max(1,visible));
            for(int i=0;i<filters.Length;i++)
            {
                var b=filters[i];
                int index=visibleFilters.IndexOf(i);
                b.gameObject.SetActive(index>=0);
                if(index<0)continue;
                var rect=(RectTransform)b.transform;
                rect.sizeDelta=new Vector2(spacing-8,40);
                rect.anchoredPosition=new Vector2(GoodsCenter+(index-(visible-1)*.5f)*spacing,59);
                bool selected=i==filter;
                b.image.color=selected?new Color32(255,244,212,255):new Color32(80,146,139,55);
                var text=b.GetComponentInChildren<Text>(true);
                text.fontSize=PearlWebProfile.LowMemory ? 24 : 21;
                text.fontStyle=selected?FontStyle.Bold:FontStyle.Normal;
                text.color=selected?new Color32(15,66,67,255):new Color32(221,245,236,255);
                text.text=i==0?"全部":group.filters[i-1].label;
            }
            if(!ui.itemScroll)return;
            int shown=0;
            for(int i=0;i<ui.categories.Length;i++)
            {
                var button=ui.categories[i];
                if(!button.gameObject.activeSelf)continue;
                var rect=(RectTransform)button.transform;
                ArrangeCategory(rect,shown++,count);
                button.GetComponentInChildren<Text>(true).text=categories[i].islandLabel;
                button.image.color=i==category?new Color32(255,205,105,255):new Color32(15,92,91,255);
                button.GetComponentInChildren<Text>().color=i==category?new Color32(15,66,67,255):new Color32(255,249,227,255);
            }
            slideTarget=null;
            ui.itemScroll.StopMovement();
            var content=ui.itemScroll.content;
            content.sizeDelta=new Vector2(Mathf.Max(VisibleTiles,offers.Count)*TileWidth,124);
            content.anchoredPosition=new Vector2(-Mathf.Clamp(scrollOffset,0,StripLimit),0);
            RefreshStrip(true);
        }
    }
}
