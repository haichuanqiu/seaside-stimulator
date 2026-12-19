using System;
using System.Collections.Generic;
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
        public Dictionary<string,string> finishDefaults=new();
        public override bool CanAlignWith(BuildingNode other) => other is HouseNode;
        public override float? ChildPlacementHeading => transform.yaw;
        public override string Type => HouseNode.Kind;
        public override BuildingNode Copy()=>new HouseNode{finishDefaults=new(finishDefaults),id=id,parentId=parentId,definitionId=definitionId,transform=transform.Copy()};
    }
    public sealed class HouseFloorNode:BuildingNode
    {
        public const string Kind = "houseFloor";
        public const int OutdoorIndex=-1,RoofIndex=-2;
        public int index;
        public override string DefaultLabel => index switch
        {
            OutdoorIndex => "室外",
            RoofIndex => "屋顶",
            _ => $"{index + 1}层"
        };
        public float elevation;
        public Dictionary<string,string> finishDefaults=new();
        public override string Type => HouseFloorNode.Kind;
        public override BuildingNode Copy()=>new HouseFloorNode{finishDefaults=new(finishDefaults),id=id,parentId=parentId,index=index,elevation=elevation};
    }
}
