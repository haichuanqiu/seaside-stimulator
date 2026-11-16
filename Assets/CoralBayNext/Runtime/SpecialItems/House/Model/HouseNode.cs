using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public static class HouseDocumentOperations
    {
        public static void Transform(BuildingDocument document,string id,WorldPose target)
        {
            if(!(document.Require(id) is HouseNode house))throw new InvalidOperationException("Target is not a house.");
            var origin=house.transform.position;float ratio=target.Scale/house.transform.scale,delta=target.Yaw-house.transform.yaw;var rotation=Quaternion.Euler(0,delta,0);
            foreach(var child in document.ItemsIn(id).Where(n=>n.id!=id)){child.transform.position=target.Position+rotation*((child.transform.position-origin)*ratio);child.transform.yaw=Mathf.Repeat(child.transform.yaw+delta,360);child.transform.scale*=ratio;}
            house.transform.position=target.Position;house.transform.yaw=Mathf.Repeat(target.Yaw,360);house.transform.scale=target.Scale;
        }
    }
    public sealed class HouseNode:SpatialNode
    {
        public string definitionId;
        public List<HouseWallAttachment> wallAttachments=new List<HouseWallAttachment>();
        public override string Type=>"house";
        public override BuildingNode Copy()=>new HouseNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy(),wallAttachments=wallAttachments.Select(a=>a.Copy()).ToList()};
    }
    public sealed class HouseWallAttachment
    {
        public string itemId,blockId,wall;
        public HouseWallAttachment Copy()=>new HouseWallAttachment{itemId=itemId,blockId=blockId,wall=wall};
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
