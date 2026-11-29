using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        static IEnumerable<BoardwalkNode> ClipPlatformRail(BuildingDocument doc,BoardwalkNode rail,SnapCurveEdge edge,PathAnchorResolver resolver)
        {
            var pieces=new List<BoardwalkNode>{rail};
            void CutGap(float from,float to)
            {
                if(to<=from+1e-6f) return;
                for(int i=pieces.Count-1;i>=0;i--)
                {
                    var piece=pieces[i];
                    var fit=(OffsetBezierPath)piece.curve;
                    if(fit.edgeFrom>=to || fit.edgeTo<=from) continue;
                    pieces.RemoveAt(i);
                    pieces.InsertRange(i,BoardwalkRailingCut.CutFitted(doc,piece,resolver.LocalPoints(piece),
                        edge.SpanCount,new Vector2(from,to),resolver));
                }
            }
            float start=0;
            foreach(var range in edge.Ranges){CutGap(start,range.x);start=range.y;}
            CutGap(start,1);
            return pieces;
        }

        // Call inside the geometry edit (or its preview), with every host affected by that edit.
        public List<BoardwalkNode> RefitEdgeAttachments(BuildingDocument doc, ISet<string> hosts)
        {
            var changed = new List<BoardwalkNode>();
            var providers = new HashSet<CurveEdgeProvider>();
            var paths = doc.nodes.OfType<BoardwalkNode>().ToList();
            var references = paths.SelectMany(path => path.points).Select(p => p.target)
                .Where(target => target != null).ToLookup(target => target.targetId);
            var before = Session.Document;
            var resolver = CreateAnchorResolver(doc);
            var oldResolver = CreateAnchorResolver(before);
            foreach (var rail in paths)
            {
                if (rail.curve is not OffsetBezierPath fit || !hosts.Contains(fit.edgeHostId)) continue;
                var host = doc.Require(fit.edgeHostId);
                var range = new Vector2(fit.edgeFrom,fit.edgeTo);
                var provider = DefinitionForNode(host).edgeProvider;
                var edge = provider.Edges(doc,host,resolver).First(e => e.Key == fit.edgeKey);
                SnapCurveEdge previous = null;
                if (before.Find(host.id) is BuildingNode oldHost)
                    previous = provider.Edges(before,oldHost,oldResolver).FirstOrDefault(e => e.Key == fit.edgeKey);
                if (previous != null && (range.x > 0 || range.y < 1))
                {
                    var oldRanges = previous.Ranges;
                    var ranges = edge.Ranges;
                    if (oldRanges.Count == ranges.Count)
                        for (int i=0; i<ranges.Count; i++)
                            if ((oldRanges[i]-range).sqrMagnitude < 1e-8f) { range = ranges[i]; break; }
                }
                var updated = edge.Fit(FindDefinition(rail.definitionId),host.id,rail.parentId,range);
                if (previous != null && before.Find(rail.id) is BoardwalkNode oldRail)
                    updated.PathAdjustment += oldRail.lateralOffset - previous.LateralOffset;
                var oldPoints = rail.points;
                int last = updated.points.Count-1;
                // Keep endpoint identities, including the post shared with a branch.
                updated.points[0].id = oldPoints[0].id;
                updated.points[last].id = oldPoints[oldPoints.Count-1].id;
                for (int i=1;i<Mathf.Min(last,oldPoints.Count-1);i++) updated.points[i].id = oldPoints[i].id;
                foreach (var target in references[rail.id])
                {
                    int old = oldPoints.FindIndex(q => q.id == target.pointId);
                    if (old < 0) continue;
                    float station = (old + (target.anchor == "edge" ? target.t : 0f))*last/(oldPoints.Count-1);
                    if (target.anchor == "point") target.pointId = updated.points[Mathf.RoundToInt(station)].id;
                    if (target.anchor != "edge") continue;
                    int span = Mathf.Min((int)station,last-1);
                    target.pointId = updated.points[span].id;
                    target.endPointId = updated.points[span+1].id;
                    target.t = station-span;
                }
                rail.curve = updated.curve;
                rail.transform = updated.transform;
                if(host is ItemNode { IsSeaPlatform:true })
                    changed.AddRange(ClipPlatformRail(doc,rail,edge,resolver));
                else changed.Add(rail);
                providers.Add(provider);
            }
            foreach (var provider in providers) provider.AfterPlacement(doc,resolver);
            return changed;
        }
    }
}
