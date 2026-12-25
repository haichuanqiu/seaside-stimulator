using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Providers are shared definition assets. Edges belong to one document snapshot.
    public abstract class CurveEdgeProvider : ScriptableObject
    {
        public abstract IEnumerable<SnapCurveEdge> Edges(BuildingDocument document, BuildingNode host, BuildingDefinition hostType, PathAnchorResolver resolver);
        public virtual IEnumerable<SnapCurveEdge> AttachmentEdges(BuildingDocument document, BuildingNode host,
            BuildingDefinition hostType, PathAnchorResolver resolver) => Edges(document, host, hostType, resolver);

        public IEnumerable<SnapCurveEdge> RailingEdges(BuildingDocument doc,BuildingNode host,BuildingDefinition type,PathAnchorResolver resolver)
        {
            foreach(var edge in Edges(doc,host,type,resolver))
            {
                foreach(var node in doc.nodes)
                {
                    if(node is not BezierStairNode stair)continue;
                    void Cut(StairEdgeAnchor anchor)
                    {
                        if(anchor?.hostId==host.id && anchor.edgeKey==edge.Key)
                            edge.ExcludeOpening(anchor.t,stair.width*stair.transform.scale*.5f);
                    }
                    Cut(stair.startAnchor);
                    Cut(stair.endAnchor);
                }
                yield return edge;
            }
        }

        public void AddRailings(BuildingDocument document, BuildingNode host, BuildingDefinition hostType,
            BoardwalkDefinition railing, string parentId, PathAnchorResolver resolver)
        {
            foreach(var edge in RailingEdges(document,host,hostType,resolver))
                foreach(var range in edge.RailingRanges)
                    document.nodes.Add(edge.Fit(railing,host.id,parentId,range));
            AfterPlacement(document,resolver);
        }
        public virtual void AfterPlacement(BuildingDocument document, PathAnchorResolver resolver) { }
    }

    public abstract class SnapCurveEdge
    {
        public abstract string Key { get; }
        public abstract int SpanCount { get; }
        internal virtual float RemapStation(SnapCurveEdge previous,float t)=>t;
        // Uniform span parameter [0,1], including portions excluded by Ranges.
        public abstract Vector3 WorldPoint(float t);
        static readonly IReadOnlyList<Vector2> wholeEdge = System.Array.AsReadOnly(new[] { new Vector2(0,1) });
        public virtual IReadOnlyList<Vector2> Ranges => wholeEdge;
        List<Vector2> remaining;
        internal IReadOnlyList<Vector2> RailingRanges=>remaining??Ranges;
        internal void ExcludeOpening(float station,float halfWidth)
        {
            float End(int direction)
            {
                int steps=SampleCount(new Vector2(0,1));
                float t=Mathf.Clamp01(station),left=halfWidth;
                var p=WorldPoint(t);
                while(t!=(direction<0?0f:1f))
                {
                    float next=Mathf.Clamp01(t+direction/(float)steps);
                    var q=WorldPoint(next);
                    float length=Vector3.Distance(p,q);
                    if(length>left)return Mathf.Lerp(t,next,left/length);
                    left-=length;t=next;p=q;
                }
                return t;
            }
            float low=End(-1),high=End(1);
            var result=new List<Vector2>();
            foreach(var part in RailingRanges)
            {
                if(part.x<low)result.Add(new Vector2(part.x,Mathf.Min(low,part.y)));
                if(part.y>high)result.Add(new Vector2(Mathf.Max(high,part.x),part.y));
            }
            remaining=result;
        }
        public abstract NodeTransform Frame { get; }
        public virtual float LateralOffset => 0;
        // Fresh, unanchored cubic knots in Frame coordinates, before applying LateralOffset.
        protected abstract List<BoardwalkPointData> CreateGuide();

        public BoardwalkNode Fit(BuildingDefinition item, string hostId, string parent, Vector2 range)
        {
            var path = new BoardwalkNode
            {
                id = System.Guid.NewGuid().ToString("N"), definitionId = item.id,
                parentId = parent, transform = Frame.Copy(),
                curve = new OffsetBezierPath
                {
                    fittedToEdge = true, edgeHostId = hostId, edgeKey = Key, edgeFrom = range.x, edgeTo = range.y,
                    Adjustment = LateralOffset, Points = CreateGuide()
                }
            };
            if (range.x == 0 && range.y == 1) return path;
            var knots = new BezierPath.ResolvedKnots(path.points);
            foreach (var point in path.points) knots.Add(point.position);
            return BezierPathSlice.Slice(path, knots, range, out _);
        }

        internal int SampleCount(Vector2 range) => Mathf.Max(1, Mathf.CeilToInt(24 * SpanCount * (range.y-range.x)));

        internal bool TryPickAttachment(Camera camera, Vector2 pointer, ref float nearestSquared, out Vector2 range, out float parameter,Vector2? limits=null)
        {
            range = default;
            parameter = -1;
            foreach (var available in Ranges)
            {
                var section=available;
                if(limits.HasValue)
                {
                    section.x=Mathf.Max(section.x,limits.Value.x);
                    section.y=Mathf.Min(section.y,limits.Value.y);
                    if(section.y<=section.x)continue;
                }
                int steps = SampleCount(section);
                float from = section.x;
                var previous = camera.WorldToScreenPoint(WorldPoint(from));
                for (int i = 1; i <= steps; i++)
                {
                    float to = Mathf.Lerp(section.x, section.y, i / (float)steps);
                    var next = camera.WorldToScreenPoint(WorldPoint(to));
                    if (CurveScreenProjection.TryNearest(previous, next, pointer, camera.orthographic, ref nearestSquared, out float fraction))
                    {
                        range = section;
                        parameter = Mathf.Lerp(from, to, fraction);
                    }
                    previous = next;
                    from = to;
                }
            }
            return parameter >= 0;
        }
        internal bool TryPick(Camera camera, Vector2 pointer, ref float nearestSquared, out Vector2 range,out float parameter)
        {
            range = default;
            float best = nearestSquared;
            parameter = -1;
            int steps = SampleCount(new Vector2(0,1));
            var previous = camera.WorldToScreenPoint(WorldPoint(0));
            for (int i = 1; i <= steps; i++)
            {
                var next = camera.WorldToScreenPoint(WorldPoint(i/(float)steps));
                if (CurveScreenProjection.TryNearest(previous,next,pointer,camera.orthographic,ref best,out float fraction))
                    parameter = (i-1+fraction)/steps;
                previous = next;
            }
            if (parameter < 0) return false;
            foreach (var section in RailingRanges)
            {
                if (parameter < section.x || parameter > section.y) continue;
                nearestSquared = best;
                range = section;
                return true;
            }
            return false;
        }
    }

    internal static class CurveScreenProjection
    {
        internal static bool TryNearest(Vector3 start, Vector3 end, Vector2 pointer, bool orthographic,
            ref float bestSquared, out float fraction)
        {
            fraction = 0;
            if (start.z <= 0 || end.z <= 0) return false;
            Vector2 segment = end-start;
            float u = Mathf.Clamp01(Vector2.Dot(pointer-(Vector2)start,segment) / Mathf.Max(.0001f,segment.sqrMagnitude));
            float distance = (pointer-((Vector2)start+segment*u)).sqrMagnitude;
            if (distance >= bestSquared) return false;
            bestSquared = distance;
            // Perspective projection changes the interpolation parameter along a world-space segment.
            fraction = orthographic ? u : u*start.z/Mathf.Lerp(end.z,start.z,u);
            return true;
        }
    }
}
