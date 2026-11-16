using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    [Preserve] public sealed class HouseNodeCodec:SpecialNodeCodec
    {
        public override string Type=>"house";
        public override string[] Fields=>new[]{"definitionId","wallAttachments"};
        public override string[] OptionalFields=>new[]{"wallAttachments"};
        public override BuildingNode Create()=>new HouseNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>child is HouseFloorNode||child is ItemNode||child is HouseBlockNode;
        public override bool MoveDescendantsWhenDuplicated(BuildingNode node)=>true;
        public override void AfterDocumentEdited(BuildingNode node,BuildingDocument document)
        {
            var house=(HouseNode)node;
            house.wallAttachments.RemoveAll(a=>!(document.Find(a.itemId) is ItemNode)||!(document.Find(a.blockId) is HouseBlockNode)||!document.IsInside(a.itemId,house.id)||!document.IsInside(a.blockId,house.id));
        }
        public override void RemapCopiedReferences(BuildingNode node,IReadOnlyDictionary<string,string> ids)
        {
            var house=(HouseNode)node;
            house.wallAttachments.RemoveAll(a=>!ids.ContainsKey(a.itemId)||!ids.ContainsKey(a.blockId));
            foreach(var attachment in house.wallAttachments){attachment.itemId=ids[attachment.itemId];attachment.blockId=ids[attachment.blockId];}
        }
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var house=(HouseNode)node;if(string.IsNullOrEmpty(house.definitionId)||!definitionExists(house.definitionId))throw new InvalidOperationException("房屋定义不存在。");var floors=document.Children(house.id).OfType<HouseFloorNode>().ToArray();if(floors.Length==0||floors.Select(f=>f.index).Distinct().Count()!=floors.Length)throw new InvalidOperationException("房屋需要唯一的楼层。");}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var house=(HouseNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(house.definitionId);
            writer.WritePropertyName("wallAttachments");writer.WriteStartArray();
            foreach(var attachment in house.wallAttachments){writer.WriteStartObject();writer.WritePropertyName("itemId");writer.WriteValue(attachment.itemId);writer.WritePropertyName("blockId");writer.WriteValue(attachment.blockId);writer.WritePropertyName("wall");writer.WriteValue(attachment.wall);writer.WriteEndObject();}
            writer.WriteEndArray();
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var house=(HouseNode)node;house.definitionId=(string)data["definitionId"];
            if(data["wallAttachments"]==null)return;
            if(!(data["wallAttachments"] is JArray attachments))throw new JsonSerializationException("Invalid house wall attachments.");
            foreach(var entry in attachments)
            {
                if(!(entry is JObject obj)||obj.Count!=3||obj["itemId"]?.Type!=JTokenType.String||obj["blockId"]?.Type!=JTokenType.String||obj["wall"]?.Type!=JTokenType.String)throw new JsonSerializationException("Invalid house wall attachment.");
                house.wallAttachments.Add(new HouseWallAttachment{itemId=(string)obj["itemId"],blockId=(string)obj["blockId"],wall=(string)obj["wall"]});
            }
        }
    }
    [Preserve] public sealed class HouseFloorNodeCodec:SpecialNodeCodec
    {
        public override string Type=>"houseFloor";
        public override string[] Fields=>new[]{"index","elevation"};
        public override BuildingNode Create()=>new HouseFloorNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>true;
        public override bool AcceptsReparentedChild(BuildingNode parent,BuildingNode child)=>true;
        public override bool AllowsReparenting(BuildingNode node)=>false;
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var floor=(HouseFloorNode)node;if(!(document.Find(floor.parentId) is HouseNode)||floor.index<HouseFloorNode.RoofIndex||float.IsNaN(floor.elevation)||float.IsInfinity(floor.elevation))throw new InvalidOperationException("房屋楼层无效。");}
        public override void Write(JsonWriter writer,BuildingNode node){var floor=(HouseFloorNode)node;writer.WritePropertyName("index");writer.WriteValue(floor.index);writer.WritePropertyName("elevation");writer.WriteValue(floor.elevation);}
        public override void Read(JObject data,BuildingNode node){var floor=(HouseFloorNode)node;floor.index=(int)data["index"];floor.elevation=(float)data["elevation"];}
    }
}
