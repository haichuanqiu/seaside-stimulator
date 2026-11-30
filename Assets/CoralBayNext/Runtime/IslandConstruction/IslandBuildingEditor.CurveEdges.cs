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
            foreach(var range in edge.RailingRanges){CutGap(start,range.x);start=range.y;}
            CutGap(start,1);
            return pieces;
        }

        internal void TranslateSocketOwner(BuildingDocument doc,string socketId,Vector3 delta)
        {
            var target=doc.Require(socketId);
            for(var node=target;node!=null;node=doc.Find(node.parentId))
                if(node is HouseNode or AreaNode){target=node;break;}
            if(target is AreaNode)doc.TransformGroup(target.id,doc.Center(target.id)+delta,0,1);
            else
            {
                var pose=doc.World(target.id);
                ApplyPose(doc,target,new(pose.Position+delta,pose.Yaw,pose.Scale));
            }
        }

        internal void ShowSocketMove(BuildingDocument preview,bool restore,HashSet<BoardwalkViewCurrent> dragViews=null,BuildingDocument previousPreview=null)
        {
            var moved=new HashSet<string>();
            foreach(var item in preview.nodes.OfType<SpatialNode>())
                if((previousPreview ?? Session.Document).Find(item.id) is SpatialNode original && original.transform.position!=item.transform.position)
                    moved.Add(item.id);
            foreach(var id in moved.OrderBy(id=>Depth(preview,preview.Require(id))))
                if(objects.TryGetValue(id,out var root))
                    root.transform.position=(restore?Session.Document:preview).World(id).Position;
            var doc=restore?Session.Document:preview;
            var resolver=CreateAnchorResolver(doc);
            var paths=doc.nodes.OfType<BoardwalkNode>().ToArray();
            var following=PathsFollowing(paths,moved);
            var affected=paths.Where(p=>following.Contains(p.id) || moved.Contains(p.id));
            if (dragViews==null) PreviewBoardwalks(doc,affected);
            else foreach (var path in affected)
            {
                if (!objects.TryGetValue(path.id,out var root)) continue;
                var view=root.GetComponentInChildren<BoardwalkViewCurrent>(true);
                if (!view) continue;
                dragViews.Add(view);
                view.PreviewMove(path,resolver);
            }
            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
                if((moved.Contains(stair.id) || moved.Contains(stair.startAnchor?.hostId) || moved.Contains(stair.endAnchor?.hostId)) &&
                    objects.TryGetValue(stair.id,out var root))HandlerFor(stair)?.SyncView(stair,root,doc,resolver);
        }

        internal void PreviewSocketMove(BuildingDocument preview)
        {
            ResolveBuildingConnections(preview);
            ShowSocketMove(preview,false);
        }

        void ResolveBuildingConnections(BuildingDocument candidate)
        {
            PassageConnections.Resolve(Session.Document,candidate,DefinitionForNode);
            var hosts=new HashSet<string>();
            foreach(var curve in candidate.nodes.OfType<SpatialNode>())
            {
                if(!(curve is BezierStairNode || curve is BoardwalkNode {IsRailing:false}) ||
                    candidate.Find(curve.parentId) is not ItemNode host ||
                    DefinitionForNode(host)?.edgeProvider is not PassageLandings landings)continue;
                if(curve is BezierStairNode stair && stair.startAnchor?.hostId!=host.id && stair.endAnchor?.hostId!=host.id)continue;
                if(curve is BoardwalkNode path && !path.points.Any(p=>p.target?.targetId==host.id))continue;
                FitPassageWidth(curve,host,landings);
                if(curve is BoardwalkNode deck && Session.Document.Find(deck.id) is BoardwalkNode oldDeck && oldDeck.width!=deck.width)hosts.Add(deck.id);
            }
            CollectChangedPlatformEdges(Session.Document,candidate,hosts);
            foreach(var block in candidate.nodes.OfType<HouseBlockNode>())
            {
                if(Session.Document.Find(block.id) is not HouseBlockNode old)continue;
                if(old.dimensions!=block.dimensions || old.frontEave!=block.frontEave || old.backEave!=block.backEave ||
                    old.transform.position!=block.transform.position || old.transform.yaw!=block.transform.yaw ||
                    old.transform.scale!=block.transform.scale)hosts.Add(block.id);
            }
            foreach(var rail in candidate.nodes.OfType<BoardwalkNode>())
                if(rail.curve is OffsetBezierPath {fittedToEdge:true} fit && candidate.Find(fit.edgeHostId) is BezierStairNode)
                    hosts.Add(fit.edgeHostId);
            foreach(var stair in candidate.nodes.OfType<BezierStairNode>())
            {
                if(stair.startAnchor!=null)hosts.Add(stair.startAnchor.hostId);
                if(stair.endAnchor!=null)hosts.Add(stair.endAnchor.hostId);
            }
            if(hosts.Count>0)RefitEdgeAttachments(candidate,hosts);

            // A socket belongs to the entrance item. Moving its house changes the
            // resolved deck shape even though none of the deck's saved knots change.
            var movedSockets = new HashSet<string>();
            foreach (var deck in candidate.nodes.OfType<BoardwalkNode>())
            {
                if (deck.IsRailing) continue;
                foreach (var knot in deck.points)
                {
                    if (knot.target is not { anchor:"socket" } link ||
                        candidate.Find(link.targetId) is not ItemNode item ||
                        Session.Document.Find(item.id) is not ItemNode old) continue;
                    if (item.transform.position != old.transform.position || item.transform.yaw != old.transform.yaw ||
                        item.transform.scale != old.transform.scale || item.dimensions != old.dimensions)
                        movedSockets.Add(item.id);
                }
            }
            if (movedSockets.Count == 0) return;
            var affected = PathsFollowing(candidate.nodes.OfType<BoardwalkNode>().ToArray(),movedSockets);
            var resolver = new PathAnchorResolver(candidate,null,FindDefinition);
            foreach (var guide in MovingRailGuides(candidate,affected))
                guide.Apply(candidate,resolver);
        }

        static void CollectChangedPlatformEdges(BuildingDocument before,BuildingDocument after,HashSet<string> hosts)
        {
            foreach (var platform in after.nodes.OfType<ItemNode>().Where(p=>p.HasEditableOutline))
            {
                var old=before.Find(platform.id) as ItemNode;
                if (old!=null && old.parentId==platform.parentId && old.transform.position==platform.transform.position &&
                    old.transform.yaw==platform.transform.yaw && old.transform.scale==platform.transform.scale &&
                    old.dimensions==platform.dimensions && PlatformOutline.SameShape(old.platformOutline,platform.platformOutline)) continue;
                hosts.Add(platform.id);
                foreach (var ancestor in after.PlatformChain(platform.id)) hosts.Add(ancestor.id);
                foreach (var child in after.PlatformDescendants(platform.id)) hosts.Add(child.id);
            }
            foreach (var old in before.nodes.OfType<ItemNode>().Where(p=>p.IsSeaPlatform))
                if (after.Find(old.id)?.parentId!=old.parentId)
                    foreach (var ancestor in after.PlatformChain(old.parentId)) hosts.Add(ancestor.id);
        }

        static HashSet<string> PathsFollowing(BoardwalkNode[] paths,HashSet<string> moved)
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

        // Keep the pre-drag guide and authored knots fixed throughout the gesture.
        // Repeated preview frames and the final commit therefore apply the same displacement once.
        sealed class MovingRailGuide
        {
            public BoardwalkNode rail, authored;
            public BoardwalkDefinition deckType;
            public BuildingDefinition style;
            public BoardwalkNode originalGuide;
            public BoardwalkNode Guide(BuildingDocument doc, PathAnchorResolver resolver)
            {
                var fit = (OffsetBezierPath)rail.curve;
                var host = doc.Require(fit.edgeHostId);
                var edge = deckType.edgeProvider.Edges(doc,host,deckType,resolver).First(e => e.Key == fit.edgeKey);
                return edge.Fit(style,host.id,rail.parentId,new Vector2(fit.edgeFrom,fit.edgeTo));
            }

            public void Apply(BuildingDocument doc, PathAnchorResolver resolver)
            {
                var next = Guide(doc,resolver);
                if (next.points.Count != originalGuide.points.Count) return;
                PreserveKnotEdits(authored,originalGuide,next);
                for (int i=0;i<next.points.Count;i++)
                    next.points[i].id = authored.points[i].id;
                rail.points = next.points;
                rail.transform = next.transform;
            }
        }

        IEnumerable<MovingRailGuide> MovingRailGuides(BuildingDocument doc,HashSet<string> affected)
        {
            var before = Session.Document;
            var resolver = new PathAnchorResolver(before,null,FindDefinition);
            foreach (var rail in doc.nodes.OfType<BoardwalkNode>())
            {
                if (rail.curve is not OffsetBezierPath { fittedToEdge:true } fit || !affected.Contains(fit.edgeHostId) ||
                    doc.Find(fit.edgeHostId) is not BoardwalkNode deck || deck.IsRailing ||
                    before.Find(rail.id) is not BoardwalkNode previous || before.Find(deck.id) is not BoardwalkNode) continue;
                var guide = new MovingRailGuide { rail=rail, authored=previous,
                    deckType=(BoardwalkDefinition)FindDefinition(deck.definitionId), style=FindDefinition(rail.definitionId) };
                guide.originalGuide = guide.Guide(before,resolver);
                yield return guide;
            }
        }

        // Refit the guide without losing a player's snapped endpoint or hand-shaped curve.
        static void PreserveKnotEdits(BoardwalkNode rail,BoardwalkNode originalGuide,BoardwalkNode updated)
        {
            var original=originalGuide.points;
            var next=updated.points;
            if(original.Count!=next.Count)return;
            if(original.Count==rail.points.Count)
            {
                for(int i=0;i<next.Count;i++)
                {
                    var authored=rail.points[i];
                    next[i].position+=authored.position-original[i].position;
                    next[i].target=authored.target?.Copy();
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
                var hostType=DefinitionForNode(host);
                var provider = hostType.edgeProvider;
                var edge = provider.RailingEdges(doc,host,hostType,resolver).FirstOrDefault(e => e.Key == fit.edgeKey);
                if(edge==null)
                {
                    Layout.RemoveFromDocument(doc,rail.id);
                    continue;
                }
                SnapCurveEdge previous = null;
                if (before.Find(host.id) is BuildingNode oldHost)
                    previous = provider.Edges(before,oldHost,hostType,oldResolver).FirstOrDefault(e => e.Key == fit.edgeKey);
                if (previous != null && (range.x > 0 || range.y < 1))
                {
                    var oldRanges = previous.Ranges;
                    var ranges = edge.Ranges;
                    if (oldRanges.Count == ranges.Count)
                        for (int i=0; i<ranges.Count; i++)
                            if ((oldRanges[i]-range).sqrMagnitude < 1e-8f) { range = ranges[i]; break; }
                }
                var style=FindDefinition(rail.definitionId);
                var updated = edge.Fit(style,host.id,rail.parentId,range);
                if (previous != null && before.Find(rail.id) is BoardwalkNode oldRail && oldRail.curve is OffsetBezierPath oldFit)
                {
                    updated.PathAdjustment += oldRail.lateralOffset - previous.LateralOffset;
                    var originalGuide=previous.Fit(style,host.id,rail.parentId,new Vector2(oldFit.edgeFrom,oldFit.edgeTo));
                    PreserveKnotEdits(rail,originalGuide,updated);
                }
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
                if(host is ItemNode { IsSeaPlatform:true } || edge.RailingRanges!=edge.Ranges)
                    changed.AddRange(ClipPlatformRail(doc,rail,edge,resolver));
                else changed.Add(rail);
                providers.Add(provider);
            }
            foreach (var provider in providers) provider.AfterPlacement(doc,resolver);
            return changed;
        }
    }
}
