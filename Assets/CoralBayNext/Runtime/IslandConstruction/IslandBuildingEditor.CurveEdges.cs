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

        internal void FollowBoardwalkEndpoints(BuildingDocument doc,BoardwalkNode path,int edited,
            Vector3 socketDelta,bool movingSocket)
        {
            int last=path.points.Count-1;
            var resolver=CreateAnchorResolver(doc);
            var knots=resolver.LocalPoints(path);
            if(movingSocket)
                knots[edited]+=Quaternion.Euler(0,-path.transform.yaw,0)*socketDelta/path.transform.scale;

            var original=(BoardwalkNode)Session.Document.Require(path.id);
            List<Vector3> oldKnots=null;
            string driven=null;
            void Follow(int end)
            {
                var link=path.points[end].target;
                if(link?.anchor!="socket" || original.points[end].target is not {anchor:"socket"} prior ||
                    prior.targetId!=link.targetId || prior.pointId!=link.pointId)return;
                var target=doc.Require(link.targetId);
                for(var node=target;node!=null;node=doc.Find(node.parentId))
                    if(node is HouseNode or AreaNode){target=node;break;}
                if(target.id==driven)return;

                bool dragged=movingSocket && end==edited;
                var approach=PathAnchorResolver.EndpointApproach(path,knots,end);
                if(!dragged)
                {
                    oldKnots??=Anchors.LocalPoints(original);
                    var previous=PathAnchorResolver.EndpointApproach(original,oldKnots,end);
                    if(previous.normalized==approach.normalized)return;
                }
                var forward=resolver.SocketForward(link);
                float yaw=0;
                if(!path.IsRailing && (!dragged || socketDelta.x!=0 || socketDelta.z!=0) &&
                    approach.sqrMagnitude>1e-10f && forward.sqrMagnitude>1e-10f && !doc.IsInside(path.id,target.id))
                    yaw=Vector3.SignedAngle(forward,approach,Vector3.up);
                var delta=dragged ? socketDelta : Vector3.zero;
                if(delta==Vector3.zero && Mathf.Abs(yaw)<.0001f)return;
                // A rigid house can follow only one entrance at a time. Give the dragged end priority.
                driven=target.id;
                var pivot=resolver.SocketPoint(link);
                var turn=Quaternion.Euler(0,yaw,0);
                Vector3 Move(Vector3 p)=>pivot+delta+turn*(p-pivot);
                if(target is AreaNode)doc.TransformGroup(target.id,Move(doc.Center(target.id)),yaw,1);
                else
                {
                    var pose=doc.World(target.id);
                    ApplyPose(doc,target,new(Move(pose.Position),pose.Yaw+yaw,pose.Scale));
                }
            }
            Follow(edited==last ? last : 0);
            Follow(edited==last ? 0 : last);
        }

        internal void ShowSocketMove(BuildingDocument preview,bool restore,HashSet<BoardwalkViewCurrent> dragViews=null,BuildingDocument previousPreview=null,string editedPath=null)
        {
            var moved=new HashSet<string>();
            foreach(var item in preview.nodes.OfType<SpatialNode>())
                if((previousPreview ?? Session.Document).Find(item.id) is SpatialNode original &&
                    (original.transform.position!=item.transform.position || original.transform.yaw!=item.transform.yaw || original.transform.scale!=item.transform.scale ||
                    item is ItemNode current && original is ItemNode prior && (current.dimensions != prior.dimensions || current.curtainWindowId != null && current.id == dragId)))
                    moved.Add(item.id);
            foreach(var id in moved.OrderBy(id=>Depth(preview,preview.Require(id))))
                if(objects.TryGetValue(id,out var root))
                {
                    var layout=restore ? Session.Document : preview;
                    var node=(SpatialNode)layout.Require(id);
                    var pose=node.transform;
                    root.transform.SetPositionAndRotation(pose.position,Quaternion.Euler(0,pose.yaw,0));
                    float parentScale=root.transform.parent ? root.transform.parent.lossyScale.x : 1f;
                    root.transform.localScale=(node is ItemNode item ? item.dimensions : Vector3.one)*(pose.scale/Mathf.Max(.001f,parentScale));
                }
            var doc=restore?Session.Document:preview;
            var resolver=CreateAnchorResolver(doc);
            var paths=doc.nodes.OfType<BoardwalkNode>().ToArray();
            var connected=paths.Where(p=>!p.IsRailing && (moved.Contains(p.id) ||
                p.points.Any(k=>k.target!=null && moved.Contains(k.target.targetId)))).Select(p=>p.id).ToHashSet();
            if(editedPath!=null)connected.Add(editedPath);
            ExpandConnectedDecks(paths,connected);
            moved.UnionWith(connected);
            var following=PathsFollowing(paths,moved);
            var affected=paths.Where(p=>following.Contains(p.id) || moved.Contains(p.id));
            if (dragViews==null) PreviewBoardwalks(doc,affected);
            else foreach (var path in affected)
            {
                if (!objects.TryGetValue(path.id,out var root)) continue;
                var view=root.GetComponentInChildren<BoardwalkViewCurrent>(true);
                if (!view) continue;
                dragViews.Add(view);
                view.PreviewMove(path,doc,resolver);
            }
            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
                if((moved.Contains(stair.id) || moved.Contains(stair.startAnchor?.hostId) || moved.Contains(stair.endAnchor?.hostId)) &&
                    objects.TryGetValue(stair.id,out var root))HandlerFor(stair)?.SyncView(stair,root,doc,resolver);
        }

        internal void PreviewSocketMove(BuildingDocument preview,string editedPath)
        {
            ResolveBuildingConnections(preview);
            ShowSocketMove(preview,false,editedPath:editedPath);
        }

        void CollectChangedRoomEdges(BuildingDocument candidate,HashSet<string> hosts)
        {
            foreach(var block in candidate.nodes.OfType<HouseBlockNode>().ToArray())
            {
                if(houseSynchronizationScope!=null && !candidate.IsInside(block.id,houseSynchronizationScope))continue;
                if(Session.Document.Find(block.id) is not HouseBlockNode old)continue;
                var from=old.footprint ?? HouseFootprint.Rectangle;
                var to=block.footprint ?? HouseFootprint.Rectangle;
                bool shapeChanged=!from.SequenceEqual(to);
                if(shapeChanged && from.Length!=to.Length && DefinitionForNode(block) is HouseBlockDefinition type &&
                    type.edgeProvider is BalconyEdgeProvider balcony)
                    balcony.RemapEdges(candidate,old,block,type);
                if(shapeChanged || old.dimensions!=block.dimensions || old.leftExtension!=block.leftExtension || old.rightExtension!=block.rightExtension || old.frontEave!=block.frontEave ||
                    old.backEave!=block.backEave || old.transform.position!=block.transform.position ||
                    old.transform.yaw!=block.transform.yaw || old.transform.scale!=block.transform.scale)hosts.Add(block.id);
            }
        }

        void ResolveBuildingConnections(BuildingDocument candidate)
        {
            Layout.ResolveCurtains(candidate);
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
            CollectChangedRoomEdges(candidate,hosts);
            foreach(var rail in candidate.nodes.OfType<BoardwalkNode>())
                if(rail.curve is OffsetBezierPath {fittedToEdge:true} fit && candidate.Find(fit.edgeHostId) is BezierStairNode)
                    hosts.Add(fit.edgeHostId);
            foreach(var stair in candidate.nodes.OfType<BezierStairNode>())
            {
                if(stair.startAnchor!=null)hosts.Add(stair.startAnchor.hostId);
                if(stair.endAnchor!=null)hosts.Add(stair.endAnchor.hostId);
            }
            var decks=candidate.nodes.OfType<BoardwalkNode>().Where(p=>!p.IsRailing).ToArray();
            var driven=new HashSet<string>();
            foreach(var deck in decks)
            {
                foreach(var point in deck.points)
                {
                    if(point.target is not {anchor:"socket"} link || candidate.Find(link.targetId) is not SpatialNode socket)continue;
                    var old=Session.Document.Find(socket.id) as SpatialNode;
                    if(old==null || socket.transform.position!=old.transform.position || socket.transform.yaw!=old.transform.yaw ||
                        socket.transform.scale!=old.transform.scale || socket is ItemNode item && old is ItemNode prior && item.dimensions!=prior.dimensions ||
                        Session.Document.Find(deck.id) is BoardwalkNode previous &&
                        !previous.points.Any(k=>k.id==point.id && k.target?.targetId==socket.id && k.target.pointId==link.pointId))
                    {driven.Add(deck.id);break;}
                }
            }
            ExpandConnectedDecks(decks,driven);
            hosts.UnionWith(driven);
            if(hosts.Count>0)RefitEdgeAttachments(candidate,hosts,driven);
        }

        // A moving branch also changes the width and position of the opening on its parent deck.
        internal static void ExpandConnectedDecks(IEnumerable<BoardwalkNode> paths,HashSet<string> decks)
        {
            if(decks.Count==0)return;
            var ribbons=paths.Where(p=>!p.IsRailing).ToDictionary(p=>p.id);
            bool added;
            do
            {
                added=false;
                foreach(var deck in ribbons.Values)
                foreach(var point in deck.points)
                {
                    if(point.target?.targetId is not string other || !ribbons.ContainsKey(other))continue;
                    if(decks.Contains(deck.id))added|=decks.Add(other);
                    else if(decks.Contains(other))added|=decks.Add(deck.id);
                }
            }while(added);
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
                if(platform.IsPool)hosts.UnionWith(after.nodes.OfType<ItemNode>().Where(i=>i.IsSeaPlatform).Select(i=>i.id));
                foreach (var ancestor in after.PlatformChain(platform.id)) hosts.Add(ancestor.id);
                foreach (var child in after.PlatformDescendants(platform.id)) hosts.Add(child.id);
            }
            if(before.nodes.OfType<ItemNode>().Any(p=>p.IsPool && after.Find(p.id)==null))
                hosts.UnionWith(after.nodes.OfType<ItemNode>().Where(i=>i.IsSeaPlatform).Select(i=>i.id));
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
        public List<BoardwalkNode> RefitEdgeAttachments(BuildingDocument doc, ISet<string> hosts, ISet<string> socketDrivenDecks=null)
        {
            var changed = new List<BoardwalkNode>();
            var providers = new HashSet<CurveEdgeProvider>();
            var paths = doc.nodes.OfType<BoardwalkNode>().Where(path=>houseSynchronizationScope==null || doc.IsInside(path.id,houseSynchronizationScope)).ToList();
            var references = paths.SelectMany(path => path.points).Select(p => p.target)
                .Where(target => target != null).ToLookup(target => target.targetId);
            var before = Session.Document;
            // Live sockets can already be at the next pose while both layouts are being evaluated.
            bool movingSockets = socketDrivenDecks is { Count: > 0 };
            var resolver = movingSockets ? new PathAnchorResolver(doc,null,FindDefinition) : CreateAnchorResolver(doc);
            var oldResolver = movingSockets ? new PathAnchorResolver(before,null,FindDefinition) : CreateAnchorResolver(before);
            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
            {
                if(before.Find(stair.id) is not BezierStairNode oldStair)continue;
                void Remap(StairEdgeAnchor anchor,StairEdgeAnchor old)
                {
                    if(anchor==null || old==null || anchor.hostId!=old.hostId || anchor.edgeKey!=old.edgeKey || anchor.t!=old.t ||
                        !hosts.Contains(anchor.hostId) || doc.Find(anchor.hostId) is not ItemNode {HasEditableOutline:true})return;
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
                var style=FindDefinition(rail.definitionId);
                var updated = edge.Fit(style,host.id,rail.parentId,range);
                List<float> beforeTimes=null,afterTimes=null;
                if (previous != null && before.Find(rail.id) is BoardwalkNode oldRail && oldRail.curve is OffsetBezierPath oldFit)
                {
                    updated.PathAdjustment += oldRail.lateralOffset - previous.LateralOffset;
                    var originalGuide=previous.Fit(style,host.id,rail.parentId,new Vector2(oldFit.edgeFrom,oldFit.edgeTo));
                    if(host is ItemNode {HasEditableOutline:true} && previous.SpanCount!=edge.SpanCount &&
                        rail.points.Count==originalGuide.points.Count)
                    {
                        beforeTimes=BezierPathSlice.Times(oldFit.edgeFrom,oldFit.edgeTo,previous.SpanCount);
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
                if(host is ItemNode { HasEditableOutline:true } || edge.RailingRanges!=edge.Ranges)
                    changed.AddRange(ClipPlatformRail(doc,rail,edge,resolver));
                else changed.Add(rail);
                providers.Add(provider);
            }
            if(houseSynchronizationScope==null)foreach (var provider in providers) provider.AfterPlacement(doc,resolver);
            return changed;
        }
    }
}
