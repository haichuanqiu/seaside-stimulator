using System;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public static class HouseDocumentOperations
    {
        public static void Transform(BuildingDocument document,string id,WorldPose target)
        {
            if(!(document.Require(id) is HouseNode house))throw new InvalidOperationException("Target is not a house.");
            document.SetWorld(house.id,target);
        }
    }
    public sealed class HouseNode:SpatialNode
    {
        public const string Kind = "house";
        public string definitionId;
        public override string AssetId => definitionId;
        public override string Type => HouseNode.Kind;
        public override BuildingNode Copy()=>new HouseNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy()};
    }
    public sealed class HouseFloorNode:BuildingNode
    {
        public const string Kind = "houseFloor";
        public const int OutdoorIndex=-1,RoofIndex=-2;
        public int index;
        public float elevation;
        public override string Type => HouseFloorNode.Kind;
        public override BuildingNode Copy()=>new HouseFloorNode{id=id,parentId=parentId,name=name,index=index,elevation=elevation};
    }
}
