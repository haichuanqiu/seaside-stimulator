using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PearlTide.Model.Buildings
{
    public enum BezierPathKind { Ribbon, Offset }

    public enum BranchAttachment { Edge, ExistingPost }

    // Interpolating cubic Bezier spans with automatic handles derived from adjacent knots.
    public abstract class BezierPath
    {
        public List<BoardwalkPointData> Points = new()
        {
            BoardwalkPointData.Free(Vector3.zero), BoardwalkPointData.Free(Vector3.forward * 6f)
        };
        public abstract BezierPathKind Kind { get; }
        public abstract float Adjustment { get; set; }
        public virtual float Width => 0f;
        public virtual float Offset => 0f;
        public abstract BranchAttachment BranchAttachment { get; }
        public abstract BezierPath CreateBranch(float parentScale);
        public abstract float BranchBaseOffset(float parentScale, float deckHeight);
        public abstract bool ValidAdjustment { get; }

        public static BezierPath Create(BezierPathKind kind) => kind switch
        {
            BezierPathKind.Ribbon => new RibbonBezierPath(),
            BezierPathKind.Offset => new OffsetBezierPath(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public BezierPath Copy()
        {
            var copy = (BezierPath)MemberwiseClone();
            copy.Points = Points.Select(point => point.Copy()).ToList();
            return copy;
        }

        public sealed class ResolvedKnots : List<Vector3>
        {
            public readonly List<BoardwalkPointData> source;
            public ResolvedKnots(List<BoardwalkPointData> source) : base(source.Count) { this.source = source; }
        }

        public static Vector3 EvaluateSpan(Vector3 previous, Vector3 start, Vector3 end, Vector3 next, float t, Vector3? outgoing = null, Vector3? incoming = null)
        {
            Vector3 handleA = start + (outgoing ?? (end - previous) / 6f);
            Vector3 handleB = end + (incoming ?? (start - next) / 6f);
            return EvaluateCubic(start, handleA, handleB, end, t);
        }

        // One third of the cubic derivative. Work with handle vectors directly:
        // subtracting nearby sampled positions loses the direction of short trims.
        public static Vector3 SpanHandle(Vector3 delta,Vector3 outgoing,Vector3 incoming,float t)
        {
            float u=1-t;
            return u*u*outgoing+2*u*t*(delta+incoming-outgoing)-t*t*incoming;
        }

        public static Vector3 FlatDirection(Vector3 delta,Vector3 outgoing,Vector3 incoming,float t)
        {
            var tangent=SpanHandle(delta,outgoing,incoming,t);
            tangent.y=0;
            if(tangent.sqrMagnitude<1e-12f)
            {
                tangent=SpanHandle(delta,outgoing,incoming,t<.5f?t+.01f:t-.01f);
                tangent.y=0;
            }
            float length=tangent.magnitude;
            return length>1e-8f?tangent/length:Vector3.forward;
        }

        public static Vector3 FlatDirection(IReadOnlyList<Vector3> points,float t)
        {
            int last=points.Count-1;
            float scaled=Mathf.Clamp01(t)*last;
            int i=Mathf.Min(last-1,(int)scaled);
            var source=(points as ResolvedKnots)?.source;
            return FlatDirection(points[i+1]-points[i],
                source?[i].outgoing ?? (points[i+1]-points[Math.Max(0,i-1)])/6f,
                source?[i+1].incoming ?? (points[i]-points[Math.Min(last,i+2)])/6f,scaled-i);
        }

        public static Vector3 EvaluateCubic(Vector3 start, Vector3 handleA, Vector3 handleB, Vector3 end, float t)
        {
            float u = 1f - t;
            return u*u*u*start + 3f*u*u*t*handleA + 3f*u*t*t*handleB + t*t*t*end;
        }

        // Consecutive cubic spans share one endpoint: knot, handle, handle, knot, ...
        public Vector3[] GetControlPoints()
        {
            var controls = new Vector3[3 * (Points.Count - 1) + 1];
            controls[0] = Points[0].position;
            for (int i = 0; i + 1 < Points.Count; i++)
            {
                var a = Points[i];
                var b = Points[i + 1];
                controls[3*i+1] = a.position + (a.HandleToward(b.position-a.position,true) ?? (b.position - Points[Math.Max(0,i-1)].position) / 6f);
                controls[3*i+2] = b.position + (b.HandleToward(a.position-b.position,false) ?? (a.position - Points[Math.Min(Points.Count-1,i+2)].position) / 6f);
                controls[3*i+3] = b.position;
            }
            return controls;
        }

        public void SetControlPoints(Vector3[] controls)
        {
            if (controls?.Length == 2)
                controls = new[] { controls[0],Vector3.Lerp(controls[0],controls[1],1f/3f),
                    Vector3.Lerp(controls[0],controls[1],2f/3f),controls[1] };
            if (controls == null || controls.Length < 4 || (controls.Length - 1) % 3 != 0)
                throw new InvalidOperationException("贝塞尔路径的控制点不完整。");
            int count = 1 + controls.Length / 3;
            if (Points.Count != count)
                Points = Enumerable.Range(0,count).Select(i => BoardwalkPointData.Free(controls[3*i])).ToList();
            for (int i = 0; i < count; i++)
            {
                var knot = Points[i];
                knot.position = controls[3*i];
                knot.incoming = i > 0 ? controls[3*i-1] - knot.position : null;
                knot.outgoing = i+1 < count ? controls[3*i+1] - knot.position : null;
            }
        }

        public void SplitSpan(int span, float t)
        {
            var controls = GetControlPoints();
            int k = 3 * span;
            var a = Vector3.Lerp(controls[k], controls[k+1], t);
            var b = Vector3.Lerp(controls[k+1], controls[k+2], t);
            var c = Vector3.Lerp(controls[k+2], controls[k+3], t);
            var d = Vector3.Lerp(a,b,t);
            var e = Vector3.Lerp(b,c,t);
            var knot = BoardwalkPointData.Free(Vector3.Lerp(d,e,t));
            SetControlPoints(controls);
            Points[span].outgoing = a - controls[k];
            Points[span+1].incoming = c - controls[k+3];
            knot.incoming = d - knot.position;
            knot.outgoing = e - knot.position;
            Points.Insert(span+1,knot);
        }

        public static Vector3 Evaluate(IReadOnlyList<Vector3> knots, float t)
        {
            float scaled = Mathf.Clamp01(t) * (knots.Count - 1);
            int i = Mathf.Min(knots.Count - 2, Mathf.FloorToInt(scaled));
            var source = (knots as ResolvedKnots)?.source;
            return EvaluateSpan(knots[Mathf.Max(0,i-1)], knots[i], knots[i+1],
                knots[Mathf.Min(knots.Count-1,i+2)], scaled-i, source?[i].outgoing, source?[i+1].incoming);
        }
    }

    public sealed class RibbonBezierPath : BezierPath
    {
        public bool AutoGrade;
        public override BezierPathKind Kind => BezierPathKind.Ribbon;
        public override float Adjustment { get; set; } = 3f;
        public override BranchAttachment BranchAttachment => BranchAttachment.Edge;
        public override float Width => Adjustment;
        public override bool ValidAdjustment => Width >= .8f && Width <= 5f;
        public override BezierPath CreateBranch(float parentScale) =>
            new RibbonBezierPath { Adjustment = Mathf.Clamp(Width * parentScale, .8f, 5f) };
        public override float BranchBaseOffset(float parentScale, float deckHeight) =>
            deckHeight * (parentScale - 1f) - .02f;
    }

    public sealed class OffsetBezierPath : BezierPath
    {
        public bool fittedToEdge,keepElevation;
        public string edgeHostId;
        public string edgeKey;
        public int RibbonSide => edgeKey == "left" ? -1 : edgeKey == "right" ? 1 : 0;
        public float edgeFrom, edgeTo = 1f;
        public override BezierPathKind Kind => BezierPathKind.Offset;
        public override float Adjustment { get; set; }
        public override BranchAttachment BranchAttachment => BranchAttachment.ExistingPost;
        public override float Offset => Adjustment;
        public override bool ValidAdjustment => Mathf.Abs(Offset) <= (fittedToEdge ? 250f : 5f);
        // The parent post already includes its offset. Start the child at that post.
        public override BezierPath CreateBranch(float parentScale) => new OffsetBezierPath();
        public override float BranchBaseOffset(float parentScale, float deckHeight) => 0f;
    }
}
