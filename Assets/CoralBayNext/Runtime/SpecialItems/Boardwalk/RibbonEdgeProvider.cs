using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class RibbonEdgeProvider : CurveEdgeProvider
    {
        public override IEnumerable<SnapCurveEdge> Edges(BuildingDocument document, BuildingNode host, BuildingDefinition hostType, PathAnchorResolver resolver)
        {
            if(host is BezierStairNode stair)
            {
                var path=new RibbonBezierPath();
                var controls=resolver.StairControls(stair);
                path.SetControlPoints(controls);
                var turns=stair.path.Points.ConvertAll(p=>p.rightAngleTurn);
                var layout=turns.Exists(turn=>turn!=0) ? new StairLandingLayout(controls,turns.ToArray(),stair.width) : null;
                yield return new StairEdge(stair,path,-1,layout);
                yield return new StairEdge(stair,path,1,layout);
                yield break;
            }
            if (host is not BoardwalkNode deck || deck.IsRailing || deck.points.Count < 2) yield break;
            var knots = resolver.LocalPoints(deck);
            yield return new RibbonEdge(document, deck, resolver, knots, -1);
            yield return new RibbonEdge(document, deck, resolver, knots, 1);
        }

        public override void AfterPlacement(BuildingDocument document, PathAnchorResolver resolver) =>
            BoardwalkRailingCut.ConnectCornerPosts(document, resolver);

        public override IEnumerable<SnapCurveEdge> AttachmentEdges(BuildingDocument doc,BuildingNode host,
            BuildingDefinition type,PathAnchorResolver resolver) =>
            host is BezierStairNode ? System.Array.Empty<SnapCurveEdge>() : Edges(doc,host,type,resolver);

        sealed class StairEdge : SnapCurveEdge
        {
            readonly BezierStairNode stair;
            readonly RibbonBezierPath path;
            readonly BezierPath.ResolvedKnots knots;
            readonly int side;
            readonly Vector3[] controls;
            readonly StairLandingLayout layout;
            public StairEdge(BezierStairNode stair,RibbonBezierPath path,int side,StairLandingLayout layout)
            {
                this.stair=stair;this.path=path;this.side=side;this.layout=layout;
                controls=path.GetControlPoints();
                knots=new BezierPath.ResolvedKnots(path.Points);
                foreach(var point in path.Points)knots.Add(point.position);
            }
            public override string Key=>side<0?"left":"right";
            public override NodeTransform Frame=>stair.transform;
            public override int SpanCount=>knots.Count-1;
            public override float LateralOffset=>side*stair.width*Frame.scale*.5f;
            public override Vector3 WorldPoint(float t)
            {
                if(layout!=null)
                {
                    float scaled=Mathf.Clamp01(t)*SpanCount;
                    int span=Mathf.Min((int)scaled,SpanCount-1);
                    var local=layout.EdgePoint(span,scaled-span,side);
                    return Frame.position+Quaternion.Euler(0,Frame.yaw,0)*(local*Frame.scale);
                }
                Vector3 Sample(float value) { float scaled=Mathf.Clamp01(value)*SpanCount; int span=Mathf.Min((int)scaled,SpanCount-1); return BezierStairNode.Evaluate(controls,span,scaled-span); }
                var tangent=Sample(Mathf.Min(1,t+.001f))-Sample(Mathf.Max(0,t-.001f));
                var point=Sample(t)*Frame.scale+Vector3.Cross(Vector3.up,tangent).normalized*LateralOffset;
                return Frame.position+Quaternion.Euler(0,Frame.yaw,0)*point;
            }
            protected override List<BoardwalkPointData> CreateGuide()=>path.Points.ConvertAll(p=>p.Copy());
        }

        sealed class RibbonEdge : SnapCurveEdge
        {
            readonly BuildingDocument document;
            readonly BoardwalkNode deck;
            readonly PathAnchorResolver resolver;
            readonly List<Vector3> knots;
            readonly float height;
            readonly int side;
            public RibbonEdge(BuildingDocument document, BoardwalkNode deck, PathAnchorResolver resolver, List<Vector3> knots, int side)
            {
                this.document = document;
                this.deck = deck;
                this.resolver = resolver;
                this.knots = knots;
                this.side = side;
                height = resolver.SurfaceHeight(deck);
            }

            public override string Key => side < 0 ? "left" : "right";
            public override int SpanCount => knots.Count-1;
            public override NodeTransform Frame => deck.transform;
            public override float LateralOffset => side * deck.width * Frame.scale * .5f;
            public override IReadOnlyList<Vector2> Ranges => BoardwalkRailingCut.Segments(document,deck,side,resolver);
            public override Vector3 WorldPoint(float t)
            {
                float scaled = Mathf.Clamp01(t)*SpanCount;
                int span = Mathf.Min((int)scaled,SpanCount-1);
                return resolver.PlacementEdge(deck,knots,span,scaled-span,side).position + Vector3.up*(height*Frame.scale);
            }

            protected override List<BoardwalkPointData> CreateGuide()
            {
                var points = new List<BoardwalkPointData>(knots.Count);
                for (int i=0; i<knots.Count; i++)
                {
                    var point = BoardwalkPointData.Free(knots[i] + Vector3.up*height);
                    var handle = (knots[Mathf.Min(i+1,SpanCount)] - knots[Mathf.Max(0,i-1)])/6f;
                    var knot=(knots as BezierPath.ResolvedKnots)?.source[i] ?? deck.points[i];
                    if (i>0) point.incoming = knot.incoming ?? -handle;
                    if (i<SpanCount) point.outgoing = knot.outgoing ?? handle;
                    points.Add(point);
                }
                return points;
            }
        }
    }
}
