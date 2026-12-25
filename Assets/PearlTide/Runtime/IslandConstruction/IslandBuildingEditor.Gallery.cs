using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        // Shortcuts, not a second catalog. Availability, art and placement come
        // from the same definitions as the full handbook.
        static readonly string[][] rows={
            "arrival-dock reception-center sea-house starter-cottage boardwalk-open boardwalk bezier-stairs restaurant-deck pool-basin water-slide".Split(' '),
            "sea-house starter-cottage sea-house-open reception-center sea-platform undersea-dining-preset restaurant-deck restaurant-vault".Split(' '),
            "boardwalk-open boardwalk flagstone-path bezier-stairs railing timber-railing solid-timber-railing ladder stepped-dive-passage".Split(' '),
            "bed bed-blue ivory-sofa lagoon-sofa restaurant-table restaurant-chair curved-slatted-table slatted-wood-table hanging-chair indoor-plant wall-lantern rattan-pendant fruit-tray drink-tray lagoon-dining-nook reception-backdrop".Split(' '),
            "sun-lounger sun-umbrella hammock overwater-hammock hanging-chair beach-ball yacht-marina arrival-dock restaurant-deck".Split(' '),
            "pool-basin water-slide pool-ladder private-pool blue-swim-ring coral-swim-ring double-float reef-rock-06 reef-rock-10 reef-rock-12 reef-rock-16 reef-rock-21".Split(' '),
            "climbing-bougainvillea wood-pole indoor-plant crescent-palm palm-tree rain-tree hibiscus frangipani heliconia croton sea-grape".Split(' ')
        };
        static readonly string[] roomTags={"indoor-furniture","doors-windows-and-stairs","lighting-and-plants","plant","outdoor-furniture","pools-and-facilities","railings"};
        static readonly string[] roomLabels={"室内家具","门窗楼梯","灯饰","绿植","露台家具","设施","围栏"};
        int tab,roomTab;
        string[] islandLabels;
        HouseFloorNode galleryFloor;
        readonly List<BuildingDefinition> offers=new();
        readonly Dictionary<string,Texture2D> glyphs=new();
        static void UseSprite(RawImage image,Sprite icon)
        {
            var rect=icon.rect;
            var tex=icon.texture;
            image.texture=tex;
            image.uvRect=new Rect(rect.x/tex.width,rect.y/tex.height,rect.width/tex.width,rect.height/tex.height);
        }
        void ActionArt(RawImage image,int index)
        {
            string id=index switch{
                28=>"Undo",29=>"Redo",22=>"Trash",23=>"Copy",31=>"Replace",26 or 30=>"Pin",
                24=>"Layers",25=>"House",7=>"Furnish",0=>"Back",12=>"Edit",_=>null
            };
            image.color=Color.white;
            if(id==null)return;
            if(!glyphs.TryGetValue(id,out var texture))
                glyphs[id]=texture=Resources.Load<Texture2D>("PearlTide/BuildActions/"+id);
            if(texture){image.texture=texture;image.uvRect=new Rect(0,0,1,1);image.color=new Color(.08f,.32f,.32f);}
        }
        const int VisibleTiles=10;
        const float TileWidth=144f;
        int firstKey,firstTile;
        float? slideTarget;
        float islandOffset,roomOffset;
        void BindGallery(PortView ui)
        {
            if(!ui.itemScroll)return;
            islandLabels=System.Array.ConvertAll(ui.categories,b=>b.GetComponentInChildren<Text>(true).text);
            for(int i=0;i<ui.categories.Length;i++)
            {
                int n=i;
                ui.categories[i].onClick.AddListener(()=>Dispatch(()=>{
                    if(galleryFloor!=null){roomTab=n;roomOffset=0;}
                    else {tab=n;islandOffset=0;}
                    slideTarget=null;
                }));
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
            if(!portUI.gallery.activeInHierarchy || index<0 || index>=offers.Count)return;
            var entry=offers[index];
            Dispatch(()=>{
                if(entry==null){BeginSupper();return;}
                if(!Available(entry))return;
                if(swapping)
                {
                    if(objectPageId!=SelectedId)return;
                    EndSwap();
                    if(SelectedItemDefinition?.id!=entry.id)Replace(entry.id);
                    return;
                }
                if(entry.id==ArrivalDockDefinition.ItemId && ShoreOrigin!=null)ShowPlan(ShoreRole.Pier,ShoreOrigin());
                else BeginPlacement(entry.id);
            });
        }
        float StripLimit=>Mathf.Max(0,offers.Count-VisibleTiles)*TileWidth;
        void SlideBy(int step)
        {
            var scroll=portUI.itemScroll;
            scroll.StopMovement();
            float start=slideTarget ?? -scroll.content.anchoredPosition.x;
            slideTarget=Mathf.Clamp((Mathf.Round(start/TileWidth)+step)*TileWidth,0,StripLimit);
        }
        bool HandleGalleryKeys(Keyboard keyboard)
        {
            if(!portUI || !portUI.itemScroll || !portUI.gallery.activeInHierarchy || placing || dragging || transformHandlesDragging)return false;
            var scroll=portUI.itemScroll;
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
               HasFocusedInput())return false;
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
        void RefreshStrip(bool force=false)
        {
            var ui=portUI;
            float offset=Mathf.Clamp(-ui.itemScroll.content.anchoredPosition.x,0,StripLimit);
            if(!swapping){if(galleryFloor==null)islandOffset=offset;else roomOffset=offset;}
            ui.slideLeft.interactable=offset>.1f;
            ui.slideRight.interactable=offset<StripLimit-.1f;
            int start=Mathf.FloorToInt(offset/TileWidth);
            int keyStart=Mathf.RoundToInt(offset/TileWidth);
            if(!force && firstTile==start && firstKey==keyStart)return;
            firstTile=start;firstKey=keyStart;
            for(int i=0;i<ui.goods.Length;i++)
            {
                int n=start+i;
                var tile=ui.goods[i];
                tile.gameObject.SetActive(n<offers.Count);
                if(n>=offers.Count)continue;
                ((RectTransform)tile.transform).anchoredPosition=new Vector2((n+.5f)*TileWidth,0);
                var d=offers[n];
                ui.thumbnails[i].sprite=d?d.icon:FindDefinition("restaurant-table").icon;
                ui.captions[i].text=d?d.displayName:"海风晚餐";
                int key=n-keyStart;
                ui.itemKeys[i].transform.parent.gameObject.SetActive(key>=0 && key<VisibleTiles);
                ui.itemKeys[i].text=((key+1)%10).ToString();
            }
        }
        void ShowGallery(HouseFloorNode floor=null)
        {
            var ui=portUI;
            offers.Clear();
            galleryFloor=floor;
            int category=floor==null?tab:roomTab;
            if(floor!=null)
            {
                foreach(var d in BookDefinitions(floor))
                    if(d.icon && d.HasTag(roomTags[category]) && (category!=2 || !d.HasTag("plant")))
                        offers.Add(d);
            }
            else foreach(var id in rows[tab])
            {
                var d=catalog.FindDefinition(id);
                if(d && Available(d) && d.CanPlaceFromHandbook && d.icon)offers.Add(d);
            }
            if(floor==null && tab==3 && Permit?.Invoke("lesson-supper")!=false)offers.Insert(0,null);
            if(!ui.itemScroll)return;
            for(int i=0;i<ui.categories.Length;i++)
            {
                var button=ui.categories[i];
                button.GetComponentInChildren<Text>(true).text=(floor==null?islandLabels:roomLabels)[i];
                button.image.color=i==category?new Color32(255,205,105,255):new Color32(15,92,91,255);
                button.GetComponentInChildren<Text>().color=i==category?new Color32(15,66,67,255):new Color32(255,249,227,255);
            }
            slideTarget=null;
            ui.itemScroll.StopMovement();
            var content=ui.itemScroll.content;
            content.sizeDelta=new Vector2(Mathf.Max(VisibleTiles,offers.Count)*TileWidth,124);
            content.anchoredPosition=new Vector2(-Mathf.Clamp(floor==null?islandOffset:roomOffset,0,StripLimit),0);
            RefreshStrip(true);
        }
    }
}
