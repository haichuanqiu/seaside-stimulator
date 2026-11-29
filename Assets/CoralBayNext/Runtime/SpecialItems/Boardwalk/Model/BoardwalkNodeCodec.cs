using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    [Preserve] public sealed class BoardwalkNodeCodec:SpecialNodeCodec
    {
        public override string Type => BoardwalkNode.Kind;
        public override string[] Fields=>new[]{"definitionId","curveKind","width","lateralOffset","fittedToEdge","fittedToDeck","edgeHostId","deckId","edgeKey","deckSide","edgeFrom","deckFrom","edgeTo","deckTo","points","anchorsFromEnd","anchorPhase"};
        public override string[] OptionalFields=>new[]{"curveKind","lateralOffset","fittedToEdge","fittedToDeck","edgeHostId","deckId","edgeKey","deckSide","edgeFrom","deckFrom","edgeTo","deckTo","anchorsFromEnd","anchorPhase"};
        public override BuildingNode Create()=>new BoardwalkNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var path=(BoardwalkNode)node;if(string.IsNullOrEmpty(path.definitionId)||!definitionExists(path.definitionId))throw new InvalidOperationException("栈道定义不存在。");path.Validate();}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var path=(BoardwalkNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(path.definitionId);writer.WritePropertyName("curveKind");writer.WriteValue(path.curve.Kind.ToString());writer.WritePropertyName("width");writer.WriteValue(path.width);if(path.IsRailing){writer.WritePropertyName("lateralOffset");writer.WriteValue(path.lateralOffset);if (((OffsetBezierPath)path.curve).fittedToEdge){writer.WritePropertyName("fittedToEdge");writer.WriteValue(true);
                var fit = (OffsetBezierPath)path.curve;
                if (!string.IsNullOrEmpty(fit.edgeHostId))
                {
                    writer.WritePropertyName("edgeHostId"); writer.WriteValue(fit.edgeHostId);
                    writer.WritePropertyName("edgeKey"); writer.WriteValue(fit.edgeKey);
                    writer.WritePropertyName("edgeFrom"); writer.WriteValue(fit.edgeFrom);
                    writer.WritePropertyName("edgeTo"); writer.WriteValue(fit.edgeTo);
                }
            }}writer.WritePropertyName("points");writer.WriteStartArray();
            foreach(var point in path.points)
            {
                writer.WriteStartObject();writer.WritePropertyName("id");writer.WriteValue(point.id);
                if(point.incoming.HasValue){writer.WritePropertyName("incoming");WriteVector(writer,point.incoming.Value);}
                if(point.outgoing.HasValue){writer.WritePropertyName("outgoing");WriteVector(writer,point.outgoing.Value);}
                if(point.target==null){writer.WritePropertyName("position");WriteVector(writer,point.position);}
                else
                {
                    var target=point.target;writer.WritePropertyName("target");writer.WriteStartObject();writer.WritePropertyName("nodeId");writer.WriteValue(target.targetId);writer.WritePropertyName("anchor");writer.WriteValue(target.anchor);
                    if(target.anchor=="point"||target.anchor=="edge"||target.anchor=="socket"||target.anchor==HouseBlockNode.BalconyCorner){writer.WritePropertyName("pointId");writer.WriteValue(target.pointId);}
                    if(target.anchor=="edge"){writer.WritePropertyName("endPointId");writer.WriteValue(target.endPointId);writer.WritePropertyName("t");writer.WriteValue(target.t);writer.WritePropertyName("side");writer.WriteValue(target.side);}
                    writer.WritePropertyName("offset");WriteVector(writer,target.offset);writer.WriteEndObject();
                }
                writer.WriteEndObject();
            }
            writer.WriteEndArray();writer.WritePropertyName("anchorsFromEnd");writer.WriteValue(path.anchorsFromEnd);writer.WritePropertyName("anchorPhase");writer.WriteValue(path.anchorPhase);
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var path=(BoardwalkNode)node;path.definitionId=(string)data["definitionId"];
            var kind = data["curveKind"] == null
                ? (path.definitionId == BoardwalkNode.RailingId ? BezierPathKind.Offset : BezierPathKind.Ribbon)
                : (BezierPathKind)Enum.Parse(typeof(BezierPathKind), (string)data["curveKind"]);
            path.curve = BezierPath.Create(kind);
            if (path.curve is OffsetBezierPath offset)
            {
                offset.fittedToEdge = (bool?)(data["fittedToEdge"] ?? data["fittedToDeck"]) ?? false;
                offset.edgeHostId = (string)(data["edgeHostId"] ?? data["deckId"]);
                offset.edgeKey = (string)data["edgeKey"] ?? ((int?)data["deckSide"] switch { -1 => "left", 1 => "right", _ => null });
                offset.edgeFrom = (float?)(data["edgeFrom"] ?? data["deckFrom"]) ?? 0f;
                offset.edgeTo = (float?)(data["edgeTo"] ?? data["deckTo"]) ?? 1f;
            }
            path.PathAdjustment = path.IsRailing ? (float?)data["lateralOffset"] ?? 0f : (float)data["width"];
            path.anchorsFromEnd=(bool?)data["anchorsFromEnd"]??false;path.anchorPhase=(float?)data["anchorPhase"]??.5f;
            if(!(data["points"] is JArray points))throw new JsonSerializationException("栈道节点无效。");path.points=new List<BoardwalkPointData>();
            foreach(var token in points)
            {
                if(!(token is JObject entry)||entry["id"]==null||(entry["position"]==null)==(entry["target"]==null)||entry.Count!=2+(entry["incoming"]!=null?1:0)+(entry["outgoing"]!=null?1:0))throw new JsonSerializationException("节点需要位置或目标引用。");
                var point=new BoardwalkPointData{id=(string)entry["id"]};
                if(entry["incoming"]!=null)point.incoming=ReadVector(entry["incoming"]);
                if(entry["outgoing"]!=null)point.outgoing=ReadVector(entry["outgoing"]);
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
