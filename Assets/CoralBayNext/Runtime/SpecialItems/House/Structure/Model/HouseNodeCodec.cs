using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    internal static class HouseFinishDefaultsCodec
    {
        internal static void Write(JsonWriter writer,Dictionary<string,string> values)
        {
            if(values.Count==0)return;
            writer.WritePropertyName("finishDefaults");
            JObject.FromObject(values).WriteTo(writer);
        }
        internal static Dictionary<string,string> Read(JObject data) =>
            data["finishDefaults"]?.ToObject<Dictionary<string,string>>() ?? new();
    }
    [Preserve] public sealed class HouseNodeCodec:SpecialNodeCodec
    {
        public override string Type => HouseNode.Kind;
        public override string[] Fields=>new[]{"definitionId","finishDefaults"};
        public override string[] OptionalFields=>new[]{"finishDefaults"};
        public override BuildingNode Create()=>new HouseNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>child is HouseFloorNode||child is ItemNode||child is BezierStairNode||child is HouseBlockNode;
        public override bool MoveDescendantsWhenDuplicated(BuildingNode node)=>true;
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var house=(HouseNode)node;if(string.IsNullOrEmpty(house.definitionId)||!definitionExists(house.definitionId))throw new InvalidOperationException("房屋定义不存在。");var floors=document.Children(house.id).OfType<HouseFloorNode>().ToArray();if(floors.Length==0||floors.Select(f=>f.index).Distinct().Count()!=floors.Length)throw new InvalidOperationException("房屋需要唯一的楼层。");}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var house=(HouseNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(house.definitionId);HouseFinishDefaultsCodec.Write(writer,house.finishDefaults);
        }
        public override void Read(JObject data,BuildingNode node){var house=(HouseNode)node;house.definitionId=(string)data["definitionId"];house.finishDefaults=HouseFinishDefaultsCodec.Read(data); }
    }
    [Preserve] public sealed class HouseFloorNodeCodec:SpecialNodeCodec
    {
        public override string Type => HouseFloorNode.Kind;
        public override string[] Fields=>new[]{"index","elevation","finishDefaults"};
        public override string[] OptionalFields=>new[]{"finishDefaults"};
        public override BuildingNode Create()=>new HouseFloorNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>true;
        public override bool AcceptsReparentedChild(BuildingNode parent,BuildingNode child)=>true;
        public override bool AllowsReparenting(BuildingNode node)=>false;
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var floor=(HouseFloorNode)node;if(!(document.Find(floor.parentId) is HouseNode)||floor.index<HouseFloorNode.RoofIndex||float.IsNaN(floor.elevation)||float.IsInfinity(floor.elevation))throw new InvalidOperationException("房屋楼层无效。");}
        public override void Write(JsonWriter writer,BuildingNode node){var floor=(HouseFloorNode)node;writer.WritePropertyName("index");writer.WriteValue(floor.index);writer.WritePropertyName("elevation");writer.WriteValue(floor.elevation);HouseFinishDefaultsCodec.Write(writer,floor.finishDefaults);}
        public override void Read(JObject data,BuildingNode node){var floor=(HouseFloorNode)node;floor.finishDefaults=HouseFinishDefaultsCodec.Read(data);floor.index=(int)data["index"];floor.elevation=(float)data["elevation"];}
    }
}
