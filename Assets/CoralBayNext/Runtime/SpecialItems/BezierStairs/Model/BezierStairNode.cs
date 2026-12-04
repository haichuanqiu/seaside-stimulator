using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public sealed class StairEdgeAnchor
    {
        public string hostId, edgeKey;
        public float t;
        public StairEdgeAnchor Copy() => (StairEdgeAnchor)MemberwiseClone();
    }

    public sealed class BezierStairNode : SpatialNode
    {
        public const string DefinitionId = "bezier-stairs";
        public static Vector3[] DefaultControls() => new[] { Vector3.zero, new Vector3(0, 1, 2.5f), new Vector3(2.5f, 2, 5), new Vector3(5, 3, 5) };
        // Height follows horizontal distance, independently of the cubic control heights.
        public static Vector3 Evaluate(Vector3[] controls, int span, float t)
        {
            const int samples = 32;
            float total = 0, distance = 0;
            var previous = controls[0];
            int spans = (controls.Length-1)/3;
            for (int s=0; s<spans; s++)
            {
                for (int i=1; i<=samples; i++)
                {
                    float end = i/(float)samples;
                    var point = BezierPath.EvaluateCubic(controls[3*s],controls[3*s+1],controls[3*s+2],controls[3*s+3],end);
                    float length = Vector2.Distance(new Vector2(previous.x,previous.z),new Vector2(point.x,point.z));
                    total += length;
                    if (s<span || (s==span && end<=t)) distance += length;
                    else if (s==span && end-1f/samples<t) distance += length*Mathf.Clamp01((t-(end-1f/samples))*samples);
                    previous = point;
                }
            }
            var result = BezierPath.EvaluateCubic(controls[3*span],controls[3*span+1],controls[3*span+2],controls[3*span+3],t);
            result.y = Mathf.Lerp(controls[0].y,controls[^1].y,total>.00001f ? distance/total : (span+t)/spans);
            return result;
        }

        public static void SimplifyControls(Vector3[] controls)
        {
            int last=controls.Length-1;
            // Intermediate tangents are derived from adjacent knots, not editable handles.
            for(int i=3;i<last;i+=3)
            {
                var tangent=(controls[i+3]-controls[i-3])/6f;
                controls[i-1]=controls[i]-tangent;
                controls[i+1]=controls[i]+tangent;
            }
            var heights=new float[controls.Length];
            for(int i=0;i<controls.Length;i++)
            {
                int span=Mathf.Min(i/3,(controls.Length-4)/3);
                heights[i]=Evaluate(controls,span,(i-3*span)/3f).y;
            }
            for(int i=1;i<last;i++)controls[i].y=heights[i];
        }
        public StairEdgeAnchor startAnchor, endAnchor;
        public RibbonBezierPath path = new RibbonBezierPath { Adjustment = 1.5f };
        public BezierStairNode() => path.SetControlPoints(DefaultControls());
        public float width { get => path.Width; set => path.Adjustment = value; }
        public override string AssetId => DefinitionId;
        public override string Type => DefinitionId;

        public override BuildingNode Copy() => new BezierStairNode
        {
            id = id, parentId = parentId, name = name, transform = transform.Copy(),
            path = (RibbonBezierPath)path.Copy(),
            startAnchor = startAnchor?.Copy(), endAnchor = endAnchor?.Copy()
        };

    }

    [Preserve]
    public sealed class BezierStairNodeCodec : SpecialNodeCodec
    {
        public override string Type => BezierStairNode.DefinitionId;
        public override string[] Fields => new[] { "points", "width", "startAnchor", "endAnchor" };
        public override string[] OptionalFields => new[] { "startAnchor", "endAnchor" };

        public override void RemapCopiedReferences(BuildingNode node, System.Collections.Generic.IReadOnlyDictionary<string, string> ids)
        {
            var stair = (BezierStairNode)node;
            StairEdgeAnchor Remap(StairEdgeAnchor anchor)
            {
                if (anchor == null || !ids.TryGetValue(anchor.hostId, out var host)) return null;
                anchor.hostId = host;
                return anchor;
            }
            stair.startAnchor = Remap(stair.startAnchor);
            stair.endAnchor = Remap(stair.endAnchor);
        }

        public override void AfterDocumentEdited(BuildingNode node, BuildingDocument document)
        {
            var stair = (BezierStairNode)node;
            if (stair.startAnchor != null && document.Find(stair.startAnchor.hostId) == null) stair.startAnchor = null;
            if (stair.endAnchor != null && document.Find(stair.endAnchor.hostId) == null) stair.endAnchor = null;
        }

        public override BuildingNode Create() => new BezierStairNode();

        public override void Write(JsonWriter writer, BuildingNode node)
        {
            var stair = (BezierStairNode)node;
            foreach (var pair in new[] { ("startAnchor", stair.startAnchor), ("endAnchor", stair.endAnchor) })
            {
                if (pair.Item2 == null) continue;
                writer.WritePropertyName(pair.Item1);
                new JObject { ["hostId"] = pair.Item2.hostId, ["edgeKey"] = pair.Item2.edgeKey, ["t"] = pair.Item2.t }.WriteTo(writer);
            }
            writer.WritePropertyName("points");
            writer.WriteStartArray();
            foreach (var point in stair.path.GetControlPoints()) WriteVector(writer, point);
            writer.WriteEndArray();
            writer.WritePropertyName("width");
            writer.WriteValue(stair.width);
        }

        public override void Read(JObject data, BuildingNode node)
        {
            var stair = (BezierStairNode)node;
            stair.path.SetControlPoints(((JArray)data["points"]).Select(ReadVector).ToArray());
            stair.width = (float)data["width"];
            StairEdgeAnchor ReadAnchor(JToken a) => a is JObject ? new StairEdgeAnchor {
                hostId = (string)a["hostId"], edgeKey = (string)a["edgeKey"], t = (float)a["t"]
            } : null;
            stair.startAnchor = ReadAnchor(data["startAnchor"]);
            stair.endAnchor = ReadAnchor(data["endAnchor"]);
        }

        public override void Validate(BuildingNode node, BuildingDocument document, Func<string, bool> definitionExists)
        {
            var stair = (BezierStairNode)node;
            if (!definitionExists(Type) || stair.path.Points.Count < 2 ||
                !(stair.width >= 0.25f && stair.width <= 20f) ||
                stair.path.GetControlPoints().Any(p => !(p.sqrMagnitude <= 10000f)))
                throw new InvalidOperationException("楼梯曲线参数无效。");
        }
    }
}
