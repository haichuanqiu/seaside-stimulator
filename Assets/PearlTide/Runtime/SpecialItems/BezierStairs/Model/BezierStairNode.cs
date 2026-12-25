using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace PearlTide.Model.Buildings
{
    public sealed class StairEdgeAnchor
    {
        public string hostId, edgeKey;
        public float t;
        // Vertical distance from the attached edge, in stair-local metres.
        public float heightOffset;
        public StairEdgeAnchor Copy() => (StairEdgeAnchor)MemberwiseClone();
    }

    public class BezierStairNode : SpatialNode
    {
        public const string DefinitionId = "bezier-stairs";
        public static Vector3[] DefaultControls() => new[] { Vector3.zero, new Vector3(0, 1, 2.5f), new Vector3(2.5f, 2, 5), new Vector3(5, 3, 5) };
        // Each flight interpolates between its two knot heights by horizontal distance.
        public static Vector3 Evaluate(Vector3[] controls, int span, float t)
        {
            float total=MeasureSpan(controls,span,t,out float distance);
            int k=3*span;
            var result = BezierPath.EvaluateCubic(controls[k],controls[k+1],controls[k+2],controls[k+3],t);
            result.y = Mathf.Lerp(controls[k].y,controls[k+3].y,total>.00001f ? distance/total : t);
            return result;
        }

        static float MeasureSpan(Vector3[] controls,int span,float t,out float distance)
        {
            const int samples = 32;
            float total = 0;
            distance = 0;
            int k=3*span;
            var previous = controls[k];
            for (int i=1; i<=samples; i++)
            {
                var point = BezierPath.EvaluateCubic(controls[k],controls[k+1],controls[k+2],controls[k+3],i/(float)samples);
                float length = Vector2.Distance(new Vector2(previous.x,previous.z),new Vector2(point.x,point.z));
                total += length;
                distance += length*Mathf.Clamp01(t*samples-(i-1));
                previous = point;
            }
            return total;
        }

        // Use the same horizontal arc lengths as the ride mesh. Temporary handle
        // heights hold cumulative distances until the final handle pass below.
        static void GradeKnots(Vector3[] points,RibbonBezierPath path,int draggingHeight)
        {
            int start=0;
            float length=0;
            for(int k=3;k<points.Length;k+=3)
            {
                length+=MeasureSpan(points,k/3-1,1f,out _);
                points[k-1].y=length;
                if(k!=points.Length-1 && k!=draggingHeight && !path.Points[k/3].heightPinned)continue;
                for(int i=start+3;i<k;i+=3)
                {
                    float fraction=length>.00001f?points[i-1].y/length:(float)(i-start)/(k-start);
                    points[i].y=Mathf.Lerp(points[start].y,points[k].y,fraction);
                }
                start=k;
                length=0;
            }
        }

        public const float ReturnTurnDot = -.5f;

        // Separate free outer endpoints into parallel lanes. A fixed end determines its lane;
        // when both ends are fixed the landing must accommodate the available approach angles.
        static void SeparateReturnFlights(Vector3[] controls,RibbonBezierPath path,bool startFixed,bool endFixed,float width)
        {
            for (int i=3;i<controls.Length-1;i+=3)
            {
                int turn=path.Points[i/3].rightAngleTurn;
                bool moveFirst=i==3 && !startFixed, moveLast=i+3==controls.Length-1 && !endFixed;
                if (turn==0 || (!moveFirst && !moveLast)) continue;
                var before=Vector3.ProjectOnPlane(controls[i]-controls[i-3],Vector3.up);
                var after=Vector3.ProjectOnPlane(controls[i+3]-controls[i],Vector3.up);
                if (Vector3.Dot(before.normalized,after.normalized)>=ReturnTurnDot) continue;
                var axis=(before-after).normalized;
                var side=Vector3.Cross(Vector3.up,axis);
                float spacing=Vector3.Dot(before+after,side);
                float half=ReturnHalfWidth(width,before,after,axis);
                if (Mathf.Abs(spacing)>=2f*half-.0001f) continue;
                float sign=Mathf.Abs(spacing)>.0001f ? Mathf.Sign(spacing) : turn;
                if (!moveFirst || !moveLast)
                {
                    var fixedOffset=moveFirst ? after : -before;
                    var towardsKnot=-fixedOffset.normalized;
                    float sine=(moveFirst ? sign : -sign)*half/fixedOffset.magnitude;
                    axis=towardsKnot*Mathf.Sqrt(1f-sine*sine)+Vector3.Cross(Vector3.up,towardsKnot)*sine;
                    side=Vector3.Cross(Vector3.up,axis);
                }
                if (moveFirst) controls[i-3]+=side*(Vector3.Dot(before,side)-sign*half);
                if (moveLast) controls[i+3]+=side*(sign*half-Vector3.Dot(after,side));
            }
        }

        public static float ReturnHalfWidth(float width,Vector3 before,Vector3 after,Vector3 axis) =>
            Mathf.Min(width*.5f,.35f*Mathf.Min(Vector3.Dot(before,axis),-Vector3.Dot(after,axis)));

        public static void SimplifyControls(Vector3[] controls,RibbonBezierPath path,bool startFixed=false,bool endFixed=false,float? width=null,int draggingHeight=-1)
        {
            SeparateReturnFlights(controls,path,startFixed,endFixed,width ?? path.Width);
            int last=controls.Length-1;
            // Intermediate tangents are derived from adjacent knots, not editable handles.
            for(int i=3;i<last;i+=3)
            {
                int turn=path.Points[i/3].rightAngleTurn;
                if(turn!=0)
                {
                    controls[i-1]=Vector3.Lerp(controls[i],controls[i-3],1f/3f);
                    controls[i+1]=Vector3.Lerp(controls[i],controls[i+3],1f/3f);
                    continue;
                }
                var tangent=(controls[i+3]-controls[i-3])/6f;
                controls[i-1]=controls[i]-tangent;
                controls[i+1]=controls[i]+tangent;
            }
            if (path.Points.Count > 2)
            {
                if (path.Points[1].rightAngleTurn != 0) controls[1]=Vector3.Lerp(controls[0],controls[3],1f/3f);
                if (path.Points[^2].rightAngleTurn != 0) controls[^2]=Vector3.Lerp(controls[^1],controls[^4],1f/3f);
            }
            if(path.AutoGrade && last>3)GradeKnots(controls,path,draggingHeight);
            for(int k=0;k<last;k+=3)
            {
                controls[k+1].y=Evaluate(controls,k/3,1f/3f).y;
                controls[k+2].y=Evaluate(controls,k/3,2f/3f).y;
            }
        }
        public StairEdgeAnchor startAnchor, endAnchor;
        public RibbonBezierPath path = new RibbonBezierPath { Adjustment = 1.5f };
        public BezierStairNode() => path.SetControlPoints(DefaultControls());
        public float width { get => path.Width; set => path.Adjustment = value; }
        public override string AssetId => DefinitionId;
        public override string Type => DefinitionId;

        public override BuildingNode Copy() => new BezierStairNode
        {
            id = id, parentId = parentId, transform = transform.Copy(),
            path = (RibbonBezierPath)path.Copy(),
            startAnchor = startAnchor?.Copy(), endAnchor = endAnchor?.Copy()
        };

    }

    [Preserve]
    public class BezierStairNodeCodec : SpecialNodeCodec
    {
        public override string Type => BezierStairNode.DefinitionId;
        public override string[] Fields => new[] { "points", "width", "startAnchor", "endAnchor", "cornerTurns" };
        public override string[] OptionalFields => new[] { "startAnchor", "endAnchor", "cornerTurns" };

        public override System.Collections.Generic.IEnumerable<string> References(BuildingNode node)
        {
            if (node is BezierStairNode stair)
            {
                if (stair.startAnchor != null) yield return stair.startAnchor.hostId;
                if (stair.endAnchor != null) yield return stair.endAnchor.hostId;
            }
        }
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
                var anchor = new JObject { ["hostId"] = pair.Item2.hostId, ["edgeKey"] = pair.Item2.edgeKey, ["t"] = pair.Item2.t };
                if(pair.Item2.heightOffset!=0f)anchor["heightOffset"]=pair.Item2.heightOffset;
                anchor.WriteTo(writer);
            }
            writer.WritePropertyName("points");
            writer.WriteStartArray();
            foreach (var point in stair.path.GetControlPoints()) WriteVector(writer, point);
            writer.WriteEndArray();
            writer.WritePropertyName("width");
            writer.WriteValue(stair.width);
            if(stair.path.Points.Any(p=>p.rightAngleTurn!=0))
            {
                writer.WritePropertyName("cornerTurns");
                new JArray(stair.path.Points.Select(p=>p.rightAngleTurn)).WriteTo(writer);
            }
        }

        public override void Read(JObject data, BuildingNode node)
        {
            var stair = (BezierStairNode)node;
            stair.path.SetControlPoints(((JArray)data["points"]).Select(ReadVector).ToArray());
            stair.width = (float)data["width"];
            if(data["cornerTurns"] is JToken turns)
            {
                if(turns is not JArray list || list.Count!=stair.path.Points.Count)
                    throw new JsonSerializationException("Invalid stair corners.");
                for(int i=0;i<list.Count;i++)
                {
                    if(list[i].Type!=JTokenType.Integer || (int)list[i] is < -1 or > 1 ||
                        ((i==0 || i==list.Count-1) && (int)list[i]!=0))
                        throw new JsonSerializationException("Invalid stair corner.");
                    stair.path.Points[i].rightAngleTurn=(int)list[i];
                }
            }
            StairEdgeAnchor ReadAnchor(JToken a) => a is JObject ? new StairEdgeAnchor {
                hostId = (string)a["hostId"], edgeKey = (string)a["edgeKey"], t = (float)a["t"],
                heightOffset = (float?)a["heightOffset"] ?? 0f
            } : null;
            stair.startAnchor = ReadAnchor(data["startAnchor"]);
            stair.endAnchor = ReadAnchor(data["endAnchor"]);
        }

        public override void Validate(BuildingNode node, BuildingDocument document, Func<string, bool> definitionExists)
        {
            var stair = (BezierStairNode)node;
            if (!definitionExists(Type) || stair.path.Points.Count < 2 ||
                !float.IsFinite(stair.startAnchor?.heightOffset ?? 0f) || !float.IsFinite(stair.endAnchor?.heightOffset ?? 0f) ||
                !(stair.width >= 0.25f && stair.width <= 20f) ||
                stair.path.GetControlPoints().Any(p => !(p.sqrMagnitude <= 10000f)))
                throw new InvalidOperationException("楼梯曲线参数无效。");
        }
    }
}
