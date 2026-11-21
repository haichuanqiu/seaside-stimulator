using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class HouseFloorNavigation:MonoBehaviour
    {
        public IslandBuildingEditor owner;
        [System.NonSerialized] public GameObject bar;
        [System.NonSerialized] public Text houseLabel,currentFloorLabel;
        [System.NonSerialized] public Button selectHouse,nextFloor;
        [System.NonSerialized] public Button toggleObstructingWalls;
        public string HouseId{get;private set;}
        public int Level{get;private set;}=HouseFloorNode.OutdoorIndex;
        public bool HideObstructingWalls {get;private set;}=true;
        public bool WallsForcedVisible {get;private set;}
        bool CutawayEnabled => HideObstructingWalls && !WallsForcedVisible;
        bool lastForcedVisible;
        Color houseNormal,floorNormal;
        void UpdateHeldItem()
        {
            var item=owner?owner.HeldItemDefinition:null;
            WallsForcedVisible = item && item.HasTag("show-walls-while-placing");
        }
        HouseFloorNode[] Floors=>owner.Session==null||HouseId==null?new HouseFloorNode[0]:
            owner.Session.Document.Children(HouseId).OfType<HouseFloorNode>()
                .OrderBy(f=>f.index==HouseFloorNode.OutdoorIndex?0:f.index==HouseFloorNode.RoofIndex?2:1)
                .ThenBy(f=>f.index).ToArray();
        public string ActiveFloorId=>Floors.FirstOrDefault(f=>f.index==Level)?.id;
        public void BindUI()
        {
            houseNormal=selectHouse.colors.normalColor;floorNormal=nextFloor.colors.normalColor;
            selectHouse.onClick.AddListener(()=>{if(HouseId!=null)owner.SelectNode(HouseId);});
            nextFloor.onClick.AddListener(NextFloor);bar.SetActive(false);
            if(toggleObstructingWalls)toggleObstructingWalls.onClick.AddListener(ToggleWalls);
        }
        void Update()
        {
            if(HouseId==null||Level<0||!bar||!bar.activeSelf)return;
            UpdateHeldItem();bool forced=WallsForcedVisible;if(forced==lastForcedVisible)return;
            lastForcedVisible=forced;ApplyVisibility(HouseId,Level);RefreshWallButton();
        }
        void ToggleWalls()
        {
            if (HouseId == null || Level < 0) return;
            UpdateHeldItem();
            string floorId = ActiveFloorId;
            if (WallsForcedVisible && floorId == null) return;
            HideObstructingWalls = !CutawayEnabled;
            if (WallsForcedVisible)
            {
                owner.ReturnToHouseFloor(floorId);
                return;
            }
            ApplyVisibility(HouseId, Level);
            RefreshWallButton();
        }
        void RefreshWallButton()
        {
            if(!toggleObstructingWalls)return;
            bool show=HouseId!=null&&Level>=0;toggleObstructingWalls.gameObject.SetActive(show);
            toggleObstructingWalls.interactable = show;
            var text=toggleObstructingWalls.GetComponentInChildren<Text>();
            if (text) text.text = CutawayEnabled ? "遮挡隐藏：开" : "遮挡隐藏：关";
        }
        public void RefreshContext()
        {
            if(owner.Session==null){ResetContext();return;}
            var doc=owner.Session.Document;HouseNode house=null;HouseFloorNode selectedFloor=null;
            for(var node=doc.Find(owner.SelectedId);node!=null;node=doc.Find(node.parentId))
            {
                if(node is HouseFloorNode floor)selectedFloor=floor;
                if(node is HouseNode h){house=h;break;}
            }
            if(house==null){ResetContext();return;}
            if(HouseId!=house.id){HouseId=house.id;Level=HouseFloorNode.OutdoorIndex;HideObstructingWalls=true;WallsForcedVisible=false;}
            var floors=Floors;
            if(owner.SelectedId==house.id)Level=HouseFloorNode.OutdoorIndex;
            else if(selectedFloor!=null)Level=selectedFloor.index;
            else if(!floors.Any(f=>f.index==Level)&&floors.Length>0)Level=floors[0].index;
            houseLabel.text=house.name;
            currentFloorLabel.text=floors.FirstOrDefault(f=>f.index==Level)?.name??"无楼层";
            nextFloor.interactable=floors.Length>0;
            SetSelected(selectHouse,owner.SelectedId==house.id,houseNormal);
            SetSelected(nextFloor,selectedFloor!=null&&owner.SelectedId==selectedFloor.id,floorNormal);
            UpdateHeldItem();bar.SetActive(true);lastForcedVisible=WallsForcedVisible;ApplyVisibility(HouseId,Level);RefreshWallButton();
        }
        public void NextFloor()
        {
            var floors=Floors;if(floors.Length==0)return;
            int current=System.Array.FindIndex(floors,f=>f.index==Level);
            if(current>=0&&owner.SelectedId!=floors[current].id){owner.SelectNode(floors[current].id);return;}
            Switch(floors[(current+1)%floors.Length].index);
        }
        static void SetSelected(Button button,bool selected,Color normal)
        {
            var colors=button.colors;var color=selected?new Color(.32f,.82f,.77f,normal.a):normal;
            colors.normalColor=color;colors.selectedColor=color;colors.highlightedColor=Color.Lerp(color,Color.white,.12f);colors.pressedColor=Color.Lerp(color,Color.black,.12f);button.colors=colors;
        }
        public void Switch(int level)
        {
            var floor=Floors.FirstOrDefault(f=>f.index==level);if(floor==null)return;
            Level=level;owner.SelectNode(floor.id);
        }
        public void ResetContext()
        {
            if(HouseId!=null&&owner.Session!=null)ApplyVisibility(null,HouseFloorNode.OutdoorIndex);
            HouseId=null;Level=HouseFloorNode.OutdoorIndex;lastForcedVisible=false;WallsForcedVisible=false;if(bar)bar.SetActive(false);
        }
        string lastVisibleHouse;
        void ApplyVisibility(string activeHouse,int level)
        {
            if(owner.Session==null)return;
            foreach(var node in owner.Session.Document.nodes)
            {
                if(!owner.TryGetNodeObject(node.id,out var root))continue;
                if(node is HouseNode house && (house.id==activeHouse || house.id==lastVisibleHouse))
                {
                    bool current=house.id==activeHouse;
                    var view=root.GetComponentInChildren<HouseView>(true);
                    if(view)view.ShowLevel(current?level:HouseFloorNode.OutdoorIndex,owner.sceneCamera,CutawayEnabled,owner.IsEditing&&current);
                }
                if(node is HouseFloorNode floor)
                    root.SetActive(floor.parentId!=activeHouse||level<0||floor.index==HouseFloorNode.OutdoorIndex||floor.index>=0&&floor.index<=level);
            }
            lastVisibleHouse=activeHouse;
        }
    }
}
