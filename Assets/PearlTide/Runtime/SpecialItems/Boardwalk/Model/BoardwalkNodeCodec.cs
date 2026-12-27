using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace PearlTide.Model.Buildings
{
    [Preserve] public sealed class BoardwalkNodeCodec:SpecialNodeCodec
    {
        public override System.Collections.Generic.IEnumerable<string> References(BuildingNode node)
        {
            if (node is BoardwalkNode path)
            {
                if (path.curve is OffsetBezierPath fit && !string.IsNullOrEmpty(fit.edgeHostId)) yield return fit.edgeHostId;
                foreach (var point in path.points) if (point.target != null) yield return point.target.targetId;
            }
        }
        public override void RemapCopiedReferences(BuildingNode node,System.Collections.Generic.IReadOnlyDictionary<string,string> ids)
        {
            var path=(BoardwalkNode)node;
                if (path.curve is OffsetBezierPath fitted && fitted.edgeHostId != null)
                {
                    fitted.fittedToEdge = ids.TryGetValue(fitted.edgeHostId,out var deck);
                    fitted.edgeHostId = deck;
                }
                foreach (var point in path.points)
                    if (point.target != null && ids.TryGetValue(point.target.targetId,out var target))
                        point.target.targetId = target;
        }
        public override string Type => BoardwalkNode.Kind;
        public override string[] Fields=>new[]{"definitionId","panelHeight","curveKind","width","lateralOffset","keepElevation","fittedToEdge","edgeHostId","edgeKey","edgeFrom","edgeTo","points","anchorsFromEnd","anchorPhase"};
        public override string[] OptionalFields=>new[]{"panelHeight","lateralOffset","keepElevation","fittedToEdge","edgeHostId","edgeKey","edgeFrom","edgeTo"};
        public override BuildingNode Create()=>new BoardwalkNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists){var path=(BoardwalkNode)node;if(string.IsNullOrEmpty(path.definitionId)||!definitionExists(path.definitionId))throw new InvalidOperationException("栈道定义不存在。");path.Validate();}
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var path=(BoardwalkNode)node;
            if(path.panelHeight!=BoardwalkNode.DefaultPanelHeight){writer.WritePropertyName("panelHeight");writer.WriteValue(path.panelHeight);}
            writer.WritePropertyName("definitionId");writer.WriteValue(path.definitionId);writer.WritePropertyName("curveKind");writer.WriteValue(path.curve.Kind.ToString());writer.WritePropertyName("width");writer.WriteValue(path.width);if(path.IsRailing){if(((OffsetBezierPath)path.curve).keepElevation){writer.WritePropertyName("keepElevation");writer.WriteValue(true);}writer.WritePropertyName("lateralOffset");writer.WriteValue(path.lateralOffset);if (((OffsetBezierPath)path.curve).fittedToEdge){writer.WritePropertyName("fittedToEdge");writer.WriteValue(true);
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
                if(point.corner){writer.WritePropertyName("corner");writer.WriteValue(true);}
                if(point.incoming.HasValue){writer.WritePropertyName("incoming");WriteVector(writer,point.incoming.Value);}
                if(point.outgoing.HasValue){writer.WritePropertyName("outgoing");WriteVector(writer,point.outgoing.Value);}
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
            var path=(BoardwalkNode)node;path.panelHeight=(float?)data["panelHeight"] ?? BoardwalkNode.DefaultPanelHeight;path.definitionId=(string)data["definitionId"];
            var kind = (BezierPathKind)Enum.Parse(typeof(BezierPathKind), (string)data["curveKind"]);
            path.curve = BezierPath.Create(kind);
            if (path.curve is OffsetBezierPath offset)
            {
                offset.keepElevation=(bool?)data["keepElevation"]??false;
                offset.fittedToEdge = (bool?)data["fittedToEdge"] ?? false;
                offset.edgeHostId = (string)data["edgeHostId"];
                offset.edgeKey = (string)data["edgeKey"];
                if (!string.IsNullOrEmpty(offset.edgeHostId))
                {
                    offset.edgeFrom = (float)data["edgeFrom"];
                    offset.edgeTo = (float)data["edgeTo"];
                }
            }
            path.PathAdjustment = path.IsRailing ? (float)data["lateralOffset"] : (float)data["width"];
            path.anchorsFromEnd = (bool)data["anchorsFromEnd"];
            path.anchorPhase = (float)data["anchorPhase"];
            if(!(data["points"] is JArray points))throw new JsonSerializationException("栈道节点无效。");path.points=new List<BoardwalkPointData>();
            foreach(var token in points)
            {
                if(!(token is JObject entry)||entry["id"]==null||(entry["position"]==null)==(entry["target"]==null)||(entry["corner"]!=null&&entry["corner"].Type!=JTokenType.Boolean)||entry.Count!=2+(entry["corner"]!=null?1:0)+(entry["incoming"]!=null?1:0)+(entry["outgoing"]!=null?1:0))throw new JsonSerializationException("节点需要位置或目标引用。");
                var point=new BoardwalkPointData{id=(string)entry["id"],corner=(bool?)entry["corner"]??false};
                if(entry["incoming"]!=null)point.incoming=ReadVector(entry["incoming"]);
                if(entry["outgoing"]!=null)point.outgoing=ReadVector(entry["outgoing"]);
                if(entry["position"]!=null)point.position=ReadVector(entry["position"]);
                else
                {
                    var target=entry["target"] as JObject;if(target==null||target["nodeId"]==null||target["anchor"]==null||target["offset"]==null)throw new JsonSerializationException("目标引用无效。");
                    point.target = new PathAnchorReference
                    {
                        targetId = (string)target["nodeId"], anchor = (string)target["anchor"],
                        pointId = (string)target["pointId"], offset = ReadVector(target["offset"])
                    };
                    if (point.target.anchor == "edge")
                    {
                        point.target.endPointId = (string)target["endPointId"];
                        point.target.t = (float)target["t"];
                        point.target.side = (int)target["side"];
                    }
                }
                path.points.Add(point);
            }
        }
    }
}
