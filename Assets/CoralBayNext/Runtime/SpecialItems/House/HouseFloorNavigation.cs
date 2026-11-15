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
        public string HouseId{get;private set;}
        public int Level{get;private set;}=HouseFloorNode.OutdoorIndex;
        HouseFloorNode[] Floors=>owner.Session==null||HouseId==null?new HouseFloorNode[0]:
            owner.Session.Document.Children(HouseId).OfType<HouseFloorNode>()
                .OrderBy(f=>f.index==HouseFloorNode.OutdoorIndex?0:f.index==HouseFloorNode.RoofIndex?2:1)
                .ThenBy(f=>f.index).ToArray();
        public string ActiveFloorId=>Floors.FirstOrDefault(f=>f.index==Level)?.id;
        public void BindUI()
        {
            selectHouse.onClick.AddListener(()=>{if(HouseId!=null)owner.SelectNode(HouseId);});
            nextFloor.onClick.AddListener(NextFloor);bar.SetActive(false);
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
            if(HouseId!=house.id){HouseId=house.id;Level=HouseFloorNode.OutdoorIndex;}
            var floors=Floors;
            if(selectedFloor!=null)Level=selectedFloor.index;
            else if(!floors.Any(f=>f.index==Level)&&floors.Length>0)Level=floors[0].index;
            houseLabel.text=house.name;
            currentFloorLabel.text=floors.FirstOrDefault(f=>f.index==Level)?.name??"无楼层";
            nextFloor.interactable=floors.Length>0;
            bar.SetActive(true);ApplyVisibility(HouseId,Level);
        }
        public void NextFloor()
        {
            var floors=Floors;if(floors.Length==0)return;
            int current=System.Array.FindIndex(floors,f=>f.index==Level);
            Switch(floors[(current+1)%floors.Length].index);
        }
        public void Switch(int level)
        {
            var floor=Floors.FirstOrDefault(f=>f.index==level);if(floor==null)return;
            Level=level;owner.SelectNode(floor.id);
        }
        public void ResetContext()
        {
            if(HouseId!=null&&owner.Session!=null)ApplyVisibility(null,HouseFloorNode.OutdoorIndex);
            HouseId=null;Level=HouseFloorNode.OutdoorIndex;if(bar)bar.SetActive(false);
        }
        void ApplyVisibility(string activeHouse,int level)
        {
            if(owner.Session==null)return;
            foreach(var node in owner.Session.Document.nodes)
            {
                if(!owner.TryGetNodeObject(node.id,out var root))continue;
                if(node is HouseNode house){var view=root.GetComponentInChildren<HouseView>(true);if(view)view.ShowLevel(house.id==activeHouse?level:HouseFloorNode.OutdoorIndex,owner.sceneCamera);}
                if(node is HouseFloorNode floor)
                    root.SetActive(floor.parentId!=activeHouse||level<0||floor.index==HouseFloorNode.OutdoorIndex||floor.index>=0&&floor.index<=level);
            }
        }
    }
}
