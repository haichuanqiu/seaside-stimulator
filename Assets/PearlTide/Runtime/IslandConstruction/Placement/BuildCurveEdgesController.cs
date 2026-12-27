using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal sealed class BuildCurveEdgesController
    {
        readonly BuildingSession session;
        readonly BuildingLayoutCommands commands;
        readonly System.Func<BuildingNode, BuildingDefinition> definition;
        readonly System.Func<BuildingDocument, ISet<string>, ISet<string>, List<BoardwalkNode>> refit;

        internal BuildCurveEdgesController(BuildingSession session, BuildingLayoutCommands commands,
            System.Func<BuildingNode, BuildingDefinition> definition,
            System.Func<BuildingDocument, ISet<string>, ISet<string>, List<BoardwalkNode>> refit)
        {
            this.session = session;
            this.commands = commands;
            this.definition = definition;
            this.refit = refit;
        }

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

        internal static void CollectChangedPlatformEdges(BuildingDocument before,BuildingDocument after,HashSet<string> hosts)
        {
            foreach (var platform in after.nodes.OfType<ItemNode>().Where(p=>p.Has<DeckPart>()))
            {
                var old=before.Find(platform.id) as ItemNode;
                if (old!=null && old.parentId==platform.parentId && old.transform.position==platform.transform.position &&
                    old.transform.yaw==platform.transform.yaw && old.transform.scale==platform.transform.scale &&
                    old.dimensions==platform.dimensions && PlatformOutline.SameShape(old.Get<OutlinePart>()?.shape,platform.Get<OutlinePart>()?.shape)) continue;
                hosts.Add(platform.id);
                if(platform.Has<PoolPart>())hosts.UnionWith(after.nodes.OfType<ItemNode>().Where(i=>i.Has<PlatformPart>()).Select(i=>i.id));
                foreach (var ancestor in after.PlatformChain(platform.id)) hosts.Add(ancestor.id);
                foreach (var child in after.PlatformDescendants(platform.id)) hosts.Add(child.id);
            }
            if(before.nodes.OfType<ItemNode>().Any(p=>p.Has<PoolPart>() && after.Find(p.id)==null))
                hosts.UnionWith(after.nodes.OfType<ItemNode>().Where(i=>i.Has<PlatformPart>()).Select(i=>i.id));
            foreach (var old in before.nodes.OfType<ItemNode>().Where(p=>p.Has<PlatformPart>()))
                if (after.Find(old.id)?.parentId!=old.parentId)
                    foreach (var ancestor in after.PlatformChain(old.parentId)) hosts.Add(ancestor.id);
        }

        internal static void FitPassageWidth(SpatialNode curve,ItemNode host,PassageLandings landings)
        {
            float width=landings.clearWidth*host.dimensions.x*host.transform.scale;
            float local=Mathf.Clamp(width/host.transform.scale,.8f,5f);
            curve.transform.scale=width/local;
            if(curve is BezierStairNode stair)stair.width=local;
            else ((BoardwalkNode)curve).PathAdjustment=local;
        }

        internal void Prepare(BuildingDocument candidate)
        {
            if(session.NodeUpdateScope==null){ResolveBuildingConnections(candidate);return;}
            commands.Curtains.ResolveCurtains(candidate);
            var hosts=new HashSet<string>();
            HousePlacement.CollectChangedRoomEdges(session.Document,session.NodeUpdateScope,definition,candidate,hosts);
            CollectChangedPlatformEdges(session.Document,candidate,hosts);
            foreach(var stair in candidate.nodes.OfType<BezierStairNode>().Where(n=>candidate.IsInside(n.id,session.NodeUpdateScope)))hosts.Add(stair.id);
            if(hosts.Count>0)refit(candidate,hosts,null);
        }
        internal void ResolveBuildingConnections(BuildingDocument candidate)
        {
            commands.Curtains.ResolveCurtains(candidate);
            PassageConnections.Resolve(session.Document,candidate,definition);
            var hosts=new HashSet<string>();
            foreach(var curve in candidate.nodes.OfType<SpatialNode>())
            {
                if(!(curve is BezierStairNode || curve is BoardwalkNode {IsRailing:false}) ||
                    candidate.Find(curve.parentId) is not ItemNode host ||
                    definition(host)?.edgeProvider is not PassageLandings landings)continue;
                if(curve is BezierStairNode stair && stair.startAnchor?.hostId!=host.id && stair.endAnchor?.hostId!=host.id)continue;
                if(curve is BoardwalkNode path && !path.points.Any(p=>p.target?.targetId==host.id))continue;
                FitPassageWidth(curve,host,landings);
                if(curve is BoardwalkNode deck && session.Document.Find(deck.id) is BoardwalkNode oldDeck && oldDeck.width!=deck.width)hosts.Add(deck.id);
            }
            CollectChangedPlatformEdges(session.Document,candidate,hosts);
            HousePlacement.CollectChangedRoomEdges(session.Document,session.NodeUpdateScope,definition,candidate,hosts);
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
                    var old=session.Document.Find(socket.id) as SpatialNode;
                    if(old==null || socket.transform.position!=old.transform.position || socket.transform.yaw!=old.transform.yaw ||
                        socket.transform.scale!=old.transform.scale || socket is ItemNode item && old is ItemNode prior && item.dimensions!=prior.dimensions ||
                        session.Document.Find(deck.id) is BoardwalkNode previous &&
                        !previous.points.Any(k=>k.id==point.id && k.target?.targetId==socket.id && k.target.pointId==link.pointId))
                    {driven.Add(deck.id);break;}
                }
            }
            ExpandConnectedDecks(decks,driven);
            hosts.UnionWith(driven);
            if(hosts.Count>0)refit(candidate,hosts,driven);
        }
    }
}
