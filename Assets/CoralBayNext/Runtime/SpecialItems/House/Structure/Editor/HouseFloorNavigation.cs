using System;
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
        string framedFloorId;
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
            wholeHouse = new HierarchyNavigationButton(selectHouse);
            currentFloor = new HierarchyNavigationButton(nextFloor);
            selectHouse.onClick.AddListener(delegate
            {
                if (HouseId != null)
                {
                    owner.SelectNode(HouseId);
                }
            });
            nextFloor.onClick.AddListener(NextFloor);
            bar.SetActive(false);
            if ((bool)toggleObstructingWalls)
            {
                BuildActionIcon.Bind(toggleObstructingWalls, BuildActionIcon.Action.WallsFull);
                wallIcon = toggleObstructingWalls.GetComponent<IconButtonCaption>()?.icon as Image;
                fullWalls = BuildActionIcon.SpriteFor(BuildActionIcon.Action.WallsFull);
                cutawayWalls = BuildActionIcon.SpriteFor(BuildActionIcon.Action.WallsCutaway);
                wallCaption = toggleObstructingWalls.GetComponentInChildren<Text>(true);
                toggleObstructingWalls.onClick.AddListener(ToggleWalls);
            }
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
        private void RefreshWallButton()
        {
            if ((bool)toggleObstructingWalls)
            {
                bool flag = HouseId != null && Level >= 0;
                toggleObstructingWalls.interactable = flag;
                bool flag2 = flag && CutawayEnabled;
                if ((bool)wallIcon)
                {
                    wallIcon.sprite = (flag2 ? cutawayWalls : fullWalls);
                }
                if ((bool)wallCaption)
                {
                    wallCaption.text = ((!flag) ? GameText.Get("HouseFloorNavigation.RefreshWallButton") : (flag2 ? GameText.Get("HouseFloorNavigation.RefreshWallButton.2") : GameText.Get("HouseFloorNavigation.RefreshWallButton.3")));
                }
            }
        }
        public void RefreshContext()
        {
            if (owner.Session == null)
            {
                ResetContext();
                return;
            }
            BuildingDocument document = owner.Session.Document;
            HouseNode houseNode = null;
            HouseFloorNode houseFloorNode = null;
            for (BuildingNode buildingNode = document.Find(owner.SelectedId); buildingNode != null; buildingNode = document.Find(buildingNode.parentId))
            {
                if (buildingNode is HouseFloorNode houseFloorNode2)
                {
                    houseFloorNode = houseFloorNode2;
                }
                if (buildingNode is HouseNode houseNode2)
                {
                    houseNode = houseNode2;
                    break;
                }
            }
            if (houseNode == null)
            {
                ResetContext();
                return;
            }
            if(houseFloorNode==null && document.Find(owner.SelectedId) is BuildingNode selected && selected!=houseNode)
                houseFloorNode=owner.FloorForSupport(houseNode,selected);
            if (HouseId != houseNode.id)
            {
                HouseId = houseNode.id;
                Level = -1;
                WallsForcedVisible = false;
            }
            HouseFloorNode[] floors = Floors;
            if (owner.SelectedId == houseNode.id)
            {
                Level = -1;
            }
            else if (houseFloorNode != null)
            {
                Level = houseFloorNode.index;
            }
            else if (!floors.Any((HouseFloorNode f) => f.index == Level) && floors.Length != 0)
            {
                Level = floors[0].index;
            }
            houseLabel.text = owner.DisplayName(houseNode);
            currentFloorLabel.text = owner.DisplayName(floors.FirstOrDefault(f => f.index == Level)) ?? GameText.Get("HouseFloorNavigation.RefreshContext");
            nextFloor.interactable = floors.Length != 0;
            wholeHouse.SetSelected(owner.SelectedId == houseNode.id);
            currentFloor.SetSelected(houseFloorNode != null);
            UpdateHeldItem();
            bar.SetActive(true);
            lastForcedVisible = WallsForcedVisible;
            ApplyVisibility(HouseId, Level);
            if (owner.IsEditing && document.Find(owner.SelectedId) is HouseFloorNode selectedFloor && selectedFloor.index >= 0)
            {
                if (framedFloorId != selectedFloor.id && owner.TryFloorBounds(selectedFloor,out var bounds) &&
                    owner.sceneCamera && owner.sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))
                {
                    orbit.FrameFloor(bounds);
                    framedFloorId = selectedFloor.id;
                }
            }
            else framedFloorId = null;
            RefreshWallButton();
        }
        public void NextFloor()
        {
            var floors=Floors;if(floors.Length==0)return;
            int current=System.Array.FindIndex(floors,f=>f.index==Level);
            if(current>=0&&owner.SelectedId!=floors[current].id){owner.SelectNode(floors[current].id);return;}
            Switch(floors[(current+1)%floors.Length].index);
        }

        public void Switch(int level)
        {
            var floor=Floors.FirstOrDefault(f=>f.index==level);if(floor==null)return;
            Level=level;owner.SelectNode(floor.id);
        }
        public void ResetContext()
        {
            framedFloorId = null;
            if(HouseId!=null&&owner.Session!=null)ApplyVisibility(null,HouseFloorNode.OutdoorIndex);
            HouseId=null;Level=HouseFloorNode.OutdoorIndex;lastForcedVisible=false;WallsForcedVisible=false;if(bar)bar.SetActive(false);
        }
        string lastVisibleHouse;
        void ApplyVisibility(string activeHouse,int level)
        {
            if(owner.Session==null)return;
            bool previewStairHeadroom = owner.IsEditing &&
                owner.Session.Document.Find(owner.SelectedId) is BezierStairNode and not SlideNode;
            foreach(var node in owner.Session.Document.nodes)
            {
                if(!owner.TryGetNodeObject(node.id,out var root))continue;
                if(node is HouseNode house && (house.id==activeHouse || house.id==lastVisibleHouse))
                {
                    bool current=house.id==activeHouse;
                    var view=root.GetComponentInChildren<HouseView>(true);
                    if(view)view.ShowLevel(current?level:HouseFloorNode.OutdoorIndex,owner.sceneCamera,CutawayEnabled,
                        current && previewStairHeadroom, current ? owner.SelectedId : null);
                }
                if(node is HouseFloorNode floor)
                    root.SetActive(floor.parentId!=activeHouse||level<0||floor.index==HouseFloorNode.OutdoorIndex||floor.index>=0&&floor.index<=level);
            }
            lastVisibleHouse=activeHouse;
        }
        private HierarchyNavigationButton wholeHouse;

        private HierarchyNavigationButton currentFloor;

        private Image wallIcon;

        private Sprite fullWalls;

        private Sprite cutawayWalls;

        private Text wallCaption;
    }
}
