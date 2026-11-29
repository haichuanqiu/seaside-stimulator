using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    [Preserve] public sealed class SlideNodeCodec:SpecialNodeCodec
    {
        public override string Type => SlideNode.Kind;
        public override string[] Fields=>new[]{"definitionId","width","points"};
        public override BuildingNode Create()=>new SlideNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var slide=(SlideNode)node;if(string.IsNullOrEmpty(slide.definitionId)||!definitionExists(slide.definitionId))throw new InvalidOperationException("滑梯定义不存在。");slide.Validate();}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var slide=(SlideNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(slide.definitionId);writer.WritePropertyName("width");writer.WriteValue(slide.width);writer.WritePropertyName("points");writer.WriteStartArray();foreach(var point in slide.points)WriteVector(writer,point);writer.WriteEndArray();
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var slide=(SlideNode)node;slide.definitionId=(string)data["definitionId"];slide.width=(float)data["width"];
            if(!(data["points"] is JArray points))throw new JsonSerializationException("滑梯节点无效。");slide.points=points.Select(ReadVector).ToList();
        }
    }
}
