using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    [Preserve] public sealed class BoardwalkNodeCodec:SpecialNodeCodec
    {
        public override string Type=>"boardwalk";
        public override string[] Fields=>new[]{"definitionId","width","points","anchorsFromEnd","anchorPhase"};
        public override BuildingNode Create()=>new BoardwalkNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var path=(BoardwalkNode)node;if(string.IsNullOrEmpty(path.definitionId)||!definitionExists(path.definitionId))throw new InvalidOperationException("栈道定义不存在。");path.Validate();}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var path=(BoardwalkNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(path.definitionId);writer.WritePropertyName("width");writer.WriteValue(path.width);writer.WritePropertyName("points");writer.WriteStartArray();
            foreach(var point in path.points)
            {
                writer.WriteStartObject();writer.WritePropertyName("id");writer.WriteValue(point.id);
                if(point.target==null){writer.WritePropertyName("position");WriteVector(writer,point.position);}
                else
                {
                    var target=point.target;writer.WritePropertyName("target");writer.WriteStartObject();writer.WritePropertyName("nodeId");writer.WriteValue(target.targetId);writer.WritePropertyName("anchor");writer.WriteValue(target.anchor);
                    if(target.anchor=="point"||target.anchor=="edge"||target.anchor=="socket"){writer.WritePropertyName("pointId");writer.WriteValue(target.pointId);}
                    if(target.anchor=="edge"){writer.WritePropertyName("endPointId");writer.WriteValue(target.endPointId);writer.WritePropertyName("t");writer.WriteValue(target.t);writer.WritePropertyName("side");writer.WriteValue(target.side);}
                    writer.WritePropertyName("offset");WriteVector(writer,target.offset);writer.WriteEndObject();
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();writer.WritePropertyName("anchorsFromEnd");writer.WriteValue(path.anchorsFromEnd);writer.WritePropertyName("anchorPhase");writer.WriteValue(path.anchorPhase);
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var path=(BoardwalkNode)node;path.definitionId=(string)data["definitionId"];path.width=(float)data["width"];path.anchorsFromEnd=(bool?)data["anchorsFromEnd"]??false;path.anchorPhase=(float?)data["anchorPhase"]??.5f;
            if(!(data["points"] is JArray points))throw new JsonSerializationException("栈道节点无效。");path.points=new List<BoardwalkPointData>();
            foreach(var token in points)
            {
                if(!(token is JObject entry)||entry["id"]==null||(entry["position"]==null)==(entry["target"]==null)||entry.Count!=2)throw new JsonSerializationException("节点需要位置或目标引用。");
                var point=new BoardwalkPointData{id=(string)entry["id"]};
                if(entry["position"]!=null)point.position=ReadVector(entry["position"]);
                else
                {
                    var target=entry["target"] as JObject;if(target==null||target["nodeId"]==null||target["anchor"]==null||target["offset"]==null)throw new JsonSerializationException("目标引用无效。");
                    point.target=new PathAnchorReference{targetId=(string)target["nodeId"],anchor=(string)target["anchor"],pointId=(string)target["pointId"],endPointId=(string)target["endPointId"],t=(float?)target["t"]??0,side=(int?)target["side"]??0,offset=ReadVector(target["offset"])};
                }
                path.points.Add(point);
            }
        }
    }
}
