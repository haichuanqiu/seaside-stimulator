using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal static class BoardwalkRailingCut
    {
        // All ranges use the normalized parameter of the deck centerline.
        internal static List<Vector2> Segments(BuildingDocument doc, BoardwalkNode deck, int side, PathAnchorResolver resolver)
        {
            var gaps = new List<Vector2>();
            foreach (var branch in doc.nodes.OfType<BoardwalkNode>())
            foreach (var point in branch.points)
            {
                var link = point.target;
                if (branch.IsRailing || link?.anchor != "edge" || link.targetId != deck.id || link.side != side) continue;
                int i = branch.points.IndexOf(point);
                if (i != 0 && i != branch.points.Count-1) continue;
                gaps.Add(Opening(deck, branch, i, resolver));
            }
            gaps.Sort((a,b) => a.x.CompareTo(b.x));
            var segments = new List<Vector2>();
            float from = 0;
            foreach (var gap in gaps)
            {
                if (gap.x > from + .00001f) segments.Add(new Vector2(from,gap.x));
                from = Mathf.Max(from,gap.y);
            }
            if (from < .99999f) segments.Add(new Vector2(from,1));
            return segments;
        }

        static Vector2 Opening(BoardwalkNode deck, BoardwalkNode branch, int endpoint, PathAnchorResolver resolver)
        {
            var link = branch.points[endpoint].target;
            var path = resolver.LocalPoints(branch);
            var direction = path[endpoint == 0 ? 1 : endpoint-1] - path[endpoint];
            var across = Vector3.Cross(Vector3.up, Quaternion.Euler(0,branch.transform.yaw,0)*direction).normalized;
            int spans = deck.points.Count-1;
            var knots = resolver.LocalPoints(deck);
            Vector3 Edge(float u)
            {
                float scaled = u*spans;
                int i = Mathf.Min((int)scaled, spans-1);
                return resolver.At(deck,knots,i,scaled-i,link.side).position;
            }
            float center = (deck.points.FindIndex(p => p.id == link.pointId)+link.t)/spans;
            var origin = Edge(center);
            float halfWidth = branch.width*branch.transform.scale*.5f;
            float Boundary(int sign)
            {
                float inside = center;
                while (true)
                {
                    float outside = Mathf.Clamp01(inside + sign/(32f*spans));
                    if (outside == inside) return inside;
                    bool InGap(float u) => Mathf.Abs(Vector3.Dot(Edge(u)-origin,across)) < halfWidth;
                    if (!InGap(outside))
                    {
                        for (int j=0;j<20;j++)
                        {
                            float mid=(inside+outside)*.5f;
                            if (InGap(mid)) inside=mid; else outside=mid;
                        }
                        return (inside+outside)*.5f;
                    }
                    inside=outside;
                }
            }
            return new Vector2(Boundary(-1),Boundary(1));
        }

        public static void OpenEntrance(BuildingDocument doc, BoardwalkNode branch, PathAnchorResolver resolver)
        {
            var link = branch.points[0].target;
            if (branch.IsRailing || link?.anchor != "edge" || doc.Find(link.targetId) is not BoardwalkNode deck) return;
            var gap = Opening(deck,branch,0,resolver);
            int span = deck.points.FindIndex(p => p.id == link.pointId);
            var anchor = resolver.At(deck, span, link.t, link.side);
            var center = anchor.position + Vector3.up * (resolver.SurfaceHeight(deck) * deck.transform.scale);
            var path = resolver.LocalPoints(branch);
            var direction = Quaternion.Euler(0, branch.transform.yaw, 0) * (path[1] - path[0]);
            var across = Vector3.Cross(Vector3.up, direction).normalized;
            if (across.sqrMagnitude == 0) return;
            float halfWidth = branch.width * branch.transform.scale * .5f;
            foreach (var fence in doc.nodes.OfType<BoardwalkNode>().Where(n =>
                n.curve is OffsetBezierPath { fittedToEdge: true }).ToArray())
            {
                var knots = resolver.LocalPoints(fence);
                var fitted = (OffsetBezierPath)fence.curve;
                if (!string.IsNullOrEmpty(fitted.edgeHostId))
                {
                    if (fitted.edgeHostId != deck.id || fitted.RibbonSide != link.side ||
                        gap.y <= fitted.edgeFrom || gap.x >= fitted.edgeTo) continue;
                    CutFitted(doc,fence,knots,deck.points.Count-1,gap,resolver);
                    continue;
                }
                // Older fitted railings have no deck reference.
                var rotation = Quaternion.Euler(0, fence.transform.yaw, 0);
                Vector3 World(float u) => fence.transform.position + rotation *
                    (resolver.SurfacePoint(fence, knots, u) * fence.transform.scale);
                // Locate the entrance on this fence, including fences cut by an earlier branch.
                int steps = 32 * (knots.Count - 1);
                float best = float.PositiveInfinity, nearest = 0;
                var a = World(0);
                for (int i = 1; i <= steps; i++)
                {
                    var b = World(i / (float)steps);
                    var chord = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(center - a, chord) / Mathf.Max(chord.sqrMagnitude, 1e-10f));
                    float distance = (a + chord * t - center).sqrMagnitude;
                    if (distance < best) { best = distance; nearest = (i - 1 + t) / steps; }
                    a = b;
                }
                if (best > .12f * .12f) continue;

                float Margin(float u) => Mathf.Abs(Vector3.Dot(World(u) - center, across)) - halfWidth;
                float Boundary(int sign)
                {
                    float inside = nearest;
                    while (true)
                    {
                        float outside = Mathf.Clamp01(inside + sign / (float)steps);
                        if (outside == inside) return inside;
                        if (Margin(outside) >= 0)
                        {
                            for (int j = 0; j < 20; j++)
                            {
                                float mid = (inside + outside) * .5f;
                                if (Margin(mid) < 0) inside = mid;
                                else outside = mid;
                            }
                            return (inside + outside) * .5f;
                        }
                        inside = outside;
                    }
                }
                Cut(doc, fence, knots, Boundary(-1), Boundary(1), resolver);
            }
            ConnectCornerPosts(doc,resolver);
        }

        internal static bool TryCorner(BuildingDocument doc, PathAnchorResolver resolver, BoardwalkNode branch,
            int end, int side, out BoardwalkNode main, out PathAnchorResolver.Anchor corner, out float parameter)
        {
            int knot = end == 0 ? 0 : branch.points.Count-1;
            var link = branch.points[knot].target;
            main = link?.anchor == "edge" ? doc.Find(link.targetId) as BoardwalkNode : null;
            corner = default;
            parameter = 0;
            if (main == null || main.IsRailing) return false;
            var gap = Opening(main,branch,knot,resolver);
            var facing = resolver.At(branch,end == 0 ? 0 : knot-1,end,side).direction;
            var host = main;
            var knots = resolver.LocalPoints(host);
            PathAnchorResolver.Anchor At(float u)
            {
                float scaled = u*(knots.Count-1);
                int i = Mathf.Min((int)scaled,knots.Count-2);
                return resolver.At(host,knots,i,scaled-i,link.side);
            }
            var low = At(gap.x);
            var high = At(gap.y);
            bool upper = Vector3.Dot(high.position-low.position,facing) > 0;
            corner = upper ? high : low;
            parameter = upper ? gap.y : gap.x;
            return true;
        }
        internal static bool ConnectCornerPosts(BuildingDocument doc, PathAnchorResolver resolver)
        {
            var rails = doc.nodes.OfType<BoardwalkNode>()
                .Where(n => n.curve is OffsetBezierPath { edgeHostId: not null }).ToList();
            var byDeck = rails.ToLookup(n => ((OffsetBezierPath)n.curve).edgeHostId);
            bool changed = false;
            foreach (var child in rails)
            {
                var fit = (OffsetBezierPath)child.curve;
                if (doc.Find(fit.edgeHostId) is not BoardwalkNode branch) continue;
                for (int end = 0; end < 2; end++)
                {
                    if (end == 0 ? fit.edgeFrom != 0 : fit.edgeTo != 1) continue;
                    int knot = end == 0 ? 0 : child.points.Count-1;
                    var existing = child.points[knot].target;
                    int deckKnot = end == 0 ? 0 : branch.points.Count-1;
                    var link = branch.points[deckKnot].target;
                    if (existing != null && existing.targetId != link?.targetId) continue;
                    if (!TryCorner(doc,resolver,branch,end,fit.RibbonSide,out var main,out var corner,out float parameter)) continue;
                    var host = main;
                    float lift = resolver.SurfaceHeight(main);
                    foreach (var parent in byDeck[main.id])
                    {
                        var parentFit = (OffsetBezierPath)parent.curve;
                        if (parentFit.RibbonSide != link.side) continue;
                        int post;
                        if (Mathf.Abs(parentFit.edgeTo-parameter) < .00001f) post = 1;
                        else if (Mathf.Abs(parentFit.edgeFrom-parameter) < .00001f) post = 0;
                        else continue;
                        host = parent;
                        int segment = post == 0 ? 0 : parent.points.Count-2;
                        corner = resolver.At(parent,segment,post,1);
                        lift = 0;
                        break;
                    }
                    if (existing?.targetId == host.id && existing.pointId == corner.startId &&
                        existing.endPointId == corner.endId && Mathf.Abs(existing.t-corner.t)<.00001f) continue;
                    var childPoints = resolver.LocalPoints(child);
                    var rotation = Quaternion.Euler(0,child.transform.yaw-host.transform.yaw,0);
                    var edge = resolver.SurfacePoint(child,childPoints,end);
                    child.points[knot].target = new PathAnchorReference
                    {
                        anchor = "edge", targetId = host.id, side = corner.side, t = corner.t,
                        pointId = corner.startId, endPointId = corner.endId,
                        offset = Vector3.up*lift + rotation*(childPoints[knot]-edge)*(child.transform.scale/host.transform.scale)
                    };
                    changed = true;
                }
            }
            return changed;
        }
        internal static List<BoardwalkNode> CutFitted(BuildingDocument doc,BoardwalkNode fence,List<Vector3> knots,
            int spans,Vector2 gap,PathAnchorResolver resolver)
        {
            var fitted=(OffsetBezierPath)fence.curve;
            var times = BezierPathSlice.Times(fitted.edgeFrom, fitted.edgeTo, spans);
            float Local(float t)
            {
                float scaled = Mathf.Clamp(t,fitted.edgeFrom,fitted.edgeTo)*(spans);
                int i = times.FindIndex(v => v >= scaled);
                if (i <= 0) return i == 0 ? 0 : 1;
                return (i-1+Mathf.InverseLerp(times[i-1],times[i],scaled))/(times.Count-1);
            }
            return Cut(doc,fence,knots,Local(gap.x),Local(gap.y),resolver,gap);
        }

        static List<BoardwalkNode> Cut(BuildingDocument doc, BoardwalkNode source, List<Vector3> knots,
            float left, float right, PathAnchorResolver resolver, Vector2? deckGap = null)
        {
            var pieces = new List<(BoardwalkNode node, List<float> times)>();
            int spans = knots.Count - 1;
            void Keep(float from, float to)
            {
                if (to-from < .00001f) return;
                var piece = BezierPathSlice.Slice(source,knots,new Vector2(from/spans,to/spans),out var times);
                if (deckGap.HasValue && piece.curve is OffsetBezierPath fitted)
                {
                    if (from == 0) fitted.edgeTo = Mathf.Min(fitted.edgeTo,deckGap.Value.x);
                    else fitted.edgeFrom = Mathf.Max(fitted.edgeFrom,deckGap.Value.y);
                }
                pieces.Add((piece,times));
            }
            Keep(0, left * spans);
            Keep(right * spans, spans);

            // Resolve detached anchors before changing any target IDs.
            var detachable = new Dictionary<BoardwalkPointData, Vector3>();
            foreach (var child in doc.nodes.OfType<BoardwalkNode>())
            {
                if (!child.points.Any(p => p.target?.targetId == source.id)) continue;
                var local = resolver.LocalPoints(child);
                for (int i = 0; i < child.points.Count; i++)
                    if (child.points[i].target?.targetId == source.id) detachable[child.points[i]] = local[i];
            }
            foreach (var child in doc.nodes.OfType<BoardwalkNode>())
            for (int i = 0; i < child.points.Count; i++)
            {
                var point = child.points[i];
                var target = point.target;
                if (target?.targetId != source.id) continue;
                float time = source.points.FindIndex(p => p.id == target.pointId);
                if (target.anchor == "edge") time += target.t;
                var piece = pieces.Find(p => time >= p.times[0] && time <= p.times[p.times.Count-1]);
                if (piece.node == null)
                {
                    point.position = detachable[point];
                    point.target = null;
                    continue;
                }
                int k = piece.times.FindIndex(t => t >= time);
                target.targetId = piece.node.id;
                if (target.anchor != "edge") continue;
                k = Mathf.Max(0, k-1);
                target.pointId = piece.node.points[k].id;
                target.endPointId = piece.node.points[k+1].id;
                target.t = Mathf.InverseLerp(piece.times[k],piece.times[k+1],time);
            }
            int index = doc.nodes.IndexOf(source);
            doc.nodes.RemoveAt(index);
            var remaining=pieces.Select(p => p.node).ToList();
            doc.nodes.InsertRange(index,remaining);
            return remaining;
        }
    }
}