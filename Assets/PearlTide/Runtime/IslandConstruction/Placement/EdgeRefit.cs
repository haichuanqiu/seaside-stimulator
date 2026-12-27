using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Preview and commit use the same edge remapping. No input, UI, camera or save access.
    internal sealed class EdgeRefit
    {
        readonly BuildingSession session;
        readonly BuildingLayoutCommands commands;
        readonly Func<BuildingDocument, PathAnchorResolver> createResolver;
        readonly Func<string, BuildingDefinition> findDefinition;
        readonly Func<BuildingNode, BuildingDefinition> definitionForNode;

        internal EdgeRefit(BuildingSession session, BuildingLayoutCommands commands,
            Func<BuildingDocument, PathAnchorResolver> createResolver,
            Func<string, BuildingDefinition> findDefinition, Func<BuildingNode, BuildingDefinition> definitionForNode)
        {
            this.session = session;
            this.commands = commands;
            this.createResolver = createResolver;
            this.findDefinition = findDefinition;
            this.definitionForNode = definitionForNode;
        }

        static IEnumerable<BoardwalkNode> ClipPlatformRail(BuildingDocument doc,BoardwalkNode rail,SnapCurveEdge edge,PathAnchorResolver resolver)
        {
            var pieces=new List<BoardwalkNode>{rail};
            void CutGap(float from,float to,bool atCorner=false)
            {
                if(!atCorner && to<=from+1e-6f)return;
                for(int i=pieces.Count-1;i>=0;i--)
                {
                    var piece=pieces[i];
                    var fit=(OffsetBezierPath)piece.curve;
                    if(fit.edgeFrom>=to-1e-6f || fit.edgeTo<=from+1e-6f) continue;
                    pieces.RemoveAt(i);
                    pieces.InsertRange(i,BoardwalkRailingCut.CutFitted(doc,piece,resolver.LocalPoints(piece),
                        edge.SpanCount,new Vector2(from,to),resolver));
                }
            }
            float start=0;
            foreach(var range in edge.RailingRanges)
            {
                CutGap(start,range.x, start>0 && start==range.x);
                start=range.y;
            }
            CutGap(start,1);
            return pieces;
        }

        internal static HashSet<string> PathsFollowing(BoardwalkNode[] paths,HashSet<string> moved)
        {
            var affected = new HashSet<string>();
            bool added;
            do
            {
                added = false;
                foreach (var path in paths)
                {
                    bool anchored = path.points.Any(p => p.target != null &&
                        (moved.Contains(path.id) || moved.Contains(p.target.targetId) || affected.Contains(p.target.targetId)));
                    bool fitted = path.curve is OffsetBezierPath { fittedToEdge:true } fit && (affected.Contains(fit.edgeHostId) || moved.Contains(fit.edgeHostId));
                    if (anchored || fitted) added |= affected.Add(path.id);
                }
            } while (added);
            return affected;
        }

        // Refit the guide without losing a player's snapped endpoint or hand-shaped curve.
        static void PreserveKnotEdits(BoardwalkNode rail,BoardwalkNode originalGuide,BoardwalkNode updated)
        {
            var original=originalGuide.points;
            var next=updated.points;
            if(original.Count!=next.Count)return;
            if(original.Count==rail.points.Count)
            {
                // A deck gesture may have already refitted the guide before the
                // stair-opening pass. Do not apply that movement a second time.
                bool fitted=true;
                for(int i=0;i<next.Count;i++)
                {
                    var p=rail.points[i];var q=next[i];
                    if(p.position!=q.position || p.incoming!=q.incoming || p.outgoing!=q.outgoing)
                    {fitted=false;break;}
                }
                for(int i=0;i<next.Count;i++)
                {
                    var authored=rail.points[i];
                    next[i].target=authored.target?.Copy();
                    if(fitted)continue;
                    next[i].position+=authored.position-original[i].position;
                    if(authored.incoming!=original[i].incoming)next[i].incoming=authored.incoming;
                    if(authored.outgoing!=original[i].outgoing)next[i].outgoing=authored.outgoing;
                }
                return;
            }
            BezierPath.ResolvedKnots Guide(List<BoardwalkPointData> knots)
            {
                var guide=new BezierPath.ResolvedKnots(knots);
                foreach(var knot in knots)guide.Add(knot.position);
                return guide;
            }
            var oldGuide=Guide(original);
            var newGuide=Guide(next);
            updated.points=rail.points.Select(p=>p.Copy()).ToList();
            for(int i=0;i<updated.points.Count;i++)
            {
                float t=i/(float)(updated.points.Count-1);
                updated.points[i].position+=BezierPath.Evaluate(newGuide,t)-BezierPath.Evaluate(oldGuide,t);
            }
        }

        // Call inside the geometry edit (or its preview), with every host affected by that edit.
        internal List<BoardwalkNode> Apply(BuildingDocument doc, ISet<string> hosts, ISet<string> socketDrivenDecks=null)
        {
            var changed = new List<BoardwalkNode>();
            var providers = new HashSet<CurveEdgeProvider>();
            var paths = doc.nodes.OfType<BoardwalkNode>().Where(path=>session.NodeUpdateScope==null || doc.IsInside(path.id,session.NodeUpdateScope)).ToList();
            var references = paths.SelectMany(path => path.points).Select(p => p.target)
                .Where(target => target != null).ToLookup(target => target.targetId);
            var before = session.Document;
            // Live sockets can already be at the next pose while both layouts are being evaluated.
            bool movingSockets = socketDrivenDecks is { Count: > 0 };
            var resolver = movingSockets ? new PathAnchorResolver(doc,null,findDefinition) : createResolver(doc);
            var oldResolver = movingSockets ? new PathAnchorResolver(before,null,findDefinition) : createResolver(before);
            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
            {
                if(before.Find(stair.id) is not BezierStairNode oldStair)continue;
                void Remap(StairEdgeAnchor anchor,StairEdgeAnchor old)
                {
                    if(anchor==null || old==null || anchor.hostId!=old.hostId || anchor.edgeKey!=old.edgeKey || anchor.t!=old.t ||
                        !hosts.Contains(anchor.hostId) || doc.Find(anchor.hostId)?.HasPart<DeckPart>() != true)return;
                    var edge=resolver.ResolveStairAnchor(anchor);
                    if(edge!=null)anchor.t=edge.RemapStation(oldResolver.ResolveStairAnchor(old),old.t);
                    else if(anchor==stair.startAnchor)stair.startAnchor=null;
                    else stair.endAnchor=null;
                }
                Remap(stair.startAnchor,oldStair.startAnchor);
                Remap(stair.endAnchor,oldStair.endAnchor);
            }
            foreach (var rail in paths)
            {
                if (rail.curve is not OffsetBezierPath fit || !hosts.Contains(fit.edgeHostId)) continue;
                var host = doc.Require(fit.edgeHostId);
                var range = new Vector2(fit.edgeFrom,fit.edgeTo);
                var hostType=definitionForNode(host);
                var provider = hostType.edgeProvider;
                var edge = provider.RailingEdges(doc,host,hostType,resolver).FirstOrDefault(e => e.Key == fit.edgeKey);
                if(edge==null)
                {
                    commands.RemoveFromDocument(doc,rail.id);
                    continue;
                }
                SnapCurveEdge previous = null;
                if (before.Find(host.id) is BuildingNode oldHost)
                {
                    var oldKey=(before.Find(rail.id) as BoardwalkNode)?.curve is OffsetBezierPath oldPath ? oldPath.edgeKey : fit.edgeKey;
                    previous = provider.Edges(before,oldHost,hostType,oldResolver).FirstOrDefault(e => e.Key == oldKey);
                }
                if (previous != null && (range.x > 0 || range.y < 1))
                {
                    var originalRange=range;
                    range=new Vector2(edge.RemapStation(previous,range.x),edge.RemapStation(previous,range.y));
                    var oldRanges = previous.Ranges;
                    var ranges = edge.Ranges;
                    if (oldRanges.Count == ranges.Count)
                        for (int i=0; i<ranges.Count; i++)
                        {
                            var prior=oldRanges[i];
                            if(originalRange.x<prior.x-.0001f || originalRange.y>prior.y+.0001f)continue;
                            var next=ranges[i];
                            if(Mathf.Abs(originalRange.x-prior.x)<.0001f)range.x=next.x;
                            if(Mathf.Abs(originalRange.y-prior.y)<.0001f)range.y=next.y;
                            // If the opening has swallowed the entire trimmed rail, let the
                            // clipping pass remove it using its original, nonempty interval.
                            if(range.y<=range.x)range=originalRange;
                            break;
                        }
                }
                var style=findDefinition(rail.definitionId);
                var updated = edge.Fit(style,host.id,rail.parentId,range);
                List<float> beforeTimes=null,afterTimes=null;
                if (previous != null && before.Find(rail.id) is BoardwalkNode oldRail && oldRail.curve is OffsetBezierPath oldFit)
                {
                    // The candidate knots already describe the trimmed interval. Comparing
                    // against the old interval would count a trim as a manual edit as well.
                    var sourceRange=new Vector2(fit.edgeFrom,fit.edgeTo);
                    var originalGuide=previous.Fit(style,host.id,rail.parentId,sourceRange);
                    updated.PathAdjustment += (previous.LateralOffset==edge.LateralOffset
                        ? rail.lateralOffset : oldRail.lateralOffset) - previous.LateralOffset;
                    if(host?.HasPart<DeckPart>() == true && previous.SpanCount!=edge.SpanCount &&
                        rail.points.Count==originalGuide.points.Count)
                    {
                        beforeTimes=BezierPathSlice.Times(sourceRange.x,sourceRange.y,previous.SpanCount);
                        afterTimes=BezierPathSlice.Times(range.x,range.y,edge.SpanCount);
                        for(int i=0;i<rail.points.Count;i++)
                        {
                            float location=NewKnot(i);
                            int index=Mathf.RoundToInt(location);
                            if(Mathf.Abs(index-location)>.0001f)continue;
                            var next=updated.points[index];var original=originalGuide.points[i];var authored=rail.points[i];
                            next.id=authored.id;
                            next.position+=authored.position-original.position;
                            next.target=authored.target?.Copy();
                            if(authored.incoming!=original.incoming)next.incoming=authored.incoming;
                            if(authored.outgoing!=original.outgoing)next.outgoing=authored.outgoing;
                        }
                    }
                    else if(socketDrivenDecks?.Contains(host.id)==true)
                    {
                        // The fitted curve is derived from the deck. Only its links, offset and interval are authored.
                        if(rail.points.Count==updated.points.Count)
                            for(int i=0;i<rail.points.Count;i++)updated.points[i].target=rail.points[i].target?.Copy();
                        else
                        {
                            updated.points[0].target=rail.points[0].target?.Copy();
                            updated.points[updated.points.Count-1].target=rail.points[rail.points.Count-1].target?.Copy();
                        }
                    }
                    else PreserveKnotEdits(rail,originalGuide,updated);
                }
                float NewKnot(float oldKnot)
                {
                    if(beforeTimes==null)return oldKnot*(updated.points.Count-1)/(rail.points.Count-1);
                    int i=Mathf.Min((int)oldKnot,beforeTimes.Count-2);
                    float t=Mathf.Lerp(beforeTimes[i],beforeTimes[i+1],oldKnot-i)/previous.SpanCount;
                    float station=edge.RemapStation(previous,t)*edge.SpanCount;
                    int j=0;
                    while(j<afterTimes.Count-2 && afterTimes[j+1]<station)j++;
                    return j+Mathf.InverseLerp(afterTimes[j],afterTimes[j+1],station);
                }
                var oldPoints = rail.points;
                int last = updated.points.Count-1;
                // Keep endpoint identities, including the post shared with a branch.
                updated.points[0].id = oldPoints[0].id;
                updated.points[last].id = oldPoints[oldPoints.Count-1].id;
                if(beforeTimes==null)
                    for (int i=1;i<Mathf.Min(last,oldPoints.Count-1);i++) updated.points[i].id = oldPoints[i].id;
                foreach (var target in references[rail.id])
                {
                    int old = oldPoints.FindIndex(q => q.id == target.pointId);
                    if (old < 0) continue;
                    float station = NewKnot(old + (target.anchor == "edge" ? target.t : 0f));
                    if (target.anchor == "point") target.pointId = updated.points[Mathf.RoundToInt(station)].id;
                    if (target.anchor != "edge") continue;
                    int span = Mathf.Min((int)station,last-1);
                    target.pointId = updated.points[span].id;
                    target.endPointId = updated.points[span+1].id;
                    target.t = station-span;
                }
                rail.curve = updated.curve;
                rail.transform = updated.transform;
                if(host?.HasPart<DeckPart>() == true || edge.RailingRanges!=edge.Ranges)
                    changed.AddRange(ClipPlatformRail(doc,rail,edge,resolver));
                else changed.Add(rail);
                providers.Add(provider);
            }
            if(session.NodeUpdateScope==null)foreach (var provider in providers) provider.AfterPlacement(doc,resolver);
            return changed;
        }
    }
}
