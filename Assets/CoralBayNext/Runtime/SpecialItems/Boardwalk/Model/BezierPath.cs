using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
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
            float u = 1f - t;
            return u*u*u*start + 3f*u*u*t*handleA + 3f*u*t*t*handleB + t*t*t*end;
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
        public bool fittedToEdge;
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
