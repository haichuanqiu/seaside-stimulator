using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HouseEditorUI : SpecialEditorUIView
    {
        public GameObject floorBar;
        public Text houseLabel,currentFloorLabel;
        public Button selectHouse,nextFloor;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            var navigation=((HouseBuildingHandler)handler).houseNavigation;
            navigation.bar=floorBar;navigation.houseLabel=houseLabel;navigation.currentFloorLabel=currentFloorLabel;
            navigation.selectHouse=selectHouse;navigation.nextFloor=nextFloor;
            navigation.BindUI();
        }
    }
}
