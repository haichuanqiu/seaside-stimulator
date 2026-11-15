using System;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;
namespace CoralBayNext.Model.Buildings
{
    public sealed class HouseBlockNode : SpatialNode
    {
        public string definitionId;
        public int floorIndex;
        public Vector3 dimensions = Vector3.one;
        public float frontEave = .6f, backEave = .6f;
        public override string Type => "house-block";
        public override BuildingNode Copy() => new HouseBlockNode { id=id, parentId=parentId, name=name, transform=transform.Copy(), definitionId=definitionId, floorIndex=floorIndex, dimensions=dimensions, frontEave=frontEave, backEave=backEave };
    }
    [Preserve] public sealed class HouseBlockNodeCodec : SpecialNodeCodec
    {
        public override string Type => "house-block";
        public override string[] Fields => new[]{"definitionId","frontEave","backEave","floorIndex","dimensions"};
        public override BuildingNode Create() => new HouseBlockNode();
        public override void Validate(BuildingNode node, BuildingDocument document, Func<string,bool> definitionExists)
        {
            var n=(HouseBlockNode)node;
            if(!(n.dimensions.x>=.1f&&n.dimensions.x<=10&&n.dimensions.y>=.1f&&n.dimensions.y<=10&&n.dimensions.z>=.1f&&n.dimensions.z<=10))throw new InvalidOperationException("房屋体块尺寸必须在 0.1 至 10 倍之间。");
            if(string.IsNullOrEmpty(n.definitionId)||!definitionExists(n.definitionId)||!(n.frontEave>=0&&n.frontEave<=5)||!(n.backEave>=0&&n.backEave<=5))throw new InvalidOperationException("房屋体块定义无效，屋檐延伸范围为 0–5 米。");
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var n=(HouseBlockNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(n.definitionId);writer.WritePropertyName("floorIndex");writer.WriteValue(n.floorIndex);writer.WritePropertyName("dimensions");WriteVector(writer,n.dimensions);writer.WritePropertyName("frontEave");writer.WriteValue(n.frontEave);writer.WritePropertyName("backEave");writer.WriteValue(n.backEave);
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var n=(HouseBlockNode)node;n.definitionId=(string)data["definitionId"];n.floorIndex=(int?)data["floorIndex"]??0;n.dimensions=data["dimensions"]==null?Vector3.one:ReadVector(data["dimensions"]);n.frontEave=(float)data["frontEave"];n.backEave=(float)data["backEave"];
        }
    }
}
