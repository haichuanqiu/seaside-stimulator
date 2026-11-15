using System;
namespace CoralBayNext.Model.Buildings
{
    public sealed class HouseNode:SpatialNode
    {
        public string definitionId;
        public override string Type=>"house";
        public override BuildingNode Copy()=>new HouseNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy()};
    }
    public sealed class HouseFloorNode:BuildingNode
    {
        public const int OutdoorIndex=-1,RoofIndex=-2;
        public int index;
        public float elevation;
        public override string Type=>"houseFloor";
        public override BuildingNode Copy()=>new HouseFloorNode{id=id,parentId=parentId,name=name,index=index,elevation=elevation};
    }
}
