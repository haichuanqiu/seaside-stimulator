using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // One command set per loaded island. Both interaction modes edit the same session and history.
    internal sealed class BuildingLayoutCommands
    {
        readonly BuildingSession session;
        readonly SpecialBuildingHandler[] handlers;
        readonly Func<BuildingDefinition,bool> available;
        readonly Func<BuildingDocument,PathAnchorResolver> resolveAnchors;
        readonly Transform content;

        internal BuildingLayoutCommands(BuildingSession session, SpecialBuildingHandler[] handlers,
            Func<BuildingDefinition,bool> available, Func<BuildingDocument,PathAnchorResolver> resolveAnchors, Transform content)
        {
            this.session = session;
            this.handlers = handlers;
            this.available = available;
            this.resolveAnchors = resolveAnchors;
            this.content = content;
        }

        internal static bool SuspendedItem(string id) => id == "hammock" || id == "hanging-chair";
        internal string Place(BuildingDefinition definition, string parent, Vector3 position, float placementYaw, HammockEnd[] ends)
        {
            if(!available(definition)||!definition.canCreateDirectly)throw new InvalidOperationException("Item cannot be created: "+definition?.id);
            if (SuspendedItem(definition.id) && ends == null)
                throw new InvalidOperationException("请依次选择吊床的两个挂点。");
            if (!SuspendedItem(definition.id)) position.y=Mathf.Max(0f,position.y);
            string createdId = null;
            if(definition is BuildingItemDefinition item)
                session.Transaction("放置物品", () =>
                {
                    createdId = session.Add(item.id, item.displayName, parent, position);
                    if (Mathf.Abs(placementYaw) > .0001f)
                        session.SetPose(createdId, new WorldPose(position, placementYaw, 1));
                    session.Execute("配置放置物品",document=>
                    {
                        var placed=(ItemNode)document.Require(createdId);
                        if (SuspendedItem(item.id)) placed.hammockEnds = (HammockEnd[])ends.Clone();
                        foreach(var handler in handlers)handler.ConfigurePlacedItem(document,placed,item);
                    });
                    RecordOpenings(createdId, item);
                });
            else
            {
                var handler=handlers.FirstOrDefault(h => h.SupportsDefinition(definition.id));
                if(!handler)throw new InvalidOperationException("Special building handler is not configured: "+definition.id);
                createdId=handler.Create(session,definition.id,parent,position);
            }
            return createdId;
        }
        internal void Remove(string id)
        {
            session.Execute("删除物品", document =>
            {
                document.Require(id);
                var removed = new HashSet<string>(document.nodes.Where(n => n.id == id || document.IsInside(n.id, id)).Select(n => n.id));
                var resolver = resolveAnchors(document);
                var detached = new List<(BoardwalkPointData point, Vector3 position)>();
                foreach (var path in document.nodes.OfType<BoardwalkNode>())
                {
                    if (removed.Contains(path.id) || !path.points.Any(p => p.target != null && removed.Contains(p.target.targetId))) continue;
                    var positions = resolver.LocalPoints(path);
                    for (int i = 0; i < path.points.Count; i++)
                        if (path.points[i].target != null && removed.Contains(path.points[i].target.targetId))
                            detached.Add((path.points[i], positions[i]));
                }
                foreach (var entry in detached)
                {
                    entry.point.position = entry.position;
                    entry.point.target = null;
                }
                document.nodes.RemoveAll(n => removed.Contains(n.id));
            });
        }
        internal void RecordOpenings(string itemId, BuildingItemDefinition definition)
        {
            if (!definition.HasTag("wall-mounted") || !definition.prefab) return;
            var openings = definition.prefab.GetComponentsInChildren<RuntimeNegativeSpace>(true)
                .Where(cutter => cutter.volume)
                .Select(cutter => new Opening { center = cutter.volume.center, size = cutter.volume.size })
                .ToArray();
            if (openings.Length == 0) return;
            session.Execute("记录门窗洞口", doc =>
            {
                if (doc.nodes.OfType<HouseNode>().Any(house => doc.IsInside(itemId, house.id)))
                    ((ItemNode)doc.Require(itemId)).openings = openings;
            });
        }

        internal string ParentForSurface(Transform surface, RaycastHit hit)
        {
            var view = surface ? surface.GetComponentInParent<NodeView>() : null;
            if (!view || !content || !view.transform.IsChildOf(content)) return "";
            var doc = session.Document;
            var node = doc.Find(view.Id);
            var part = surface.GetComponentInParent<HouseVisualPart>();
            if (part && (node is HouseBlockNode || node is HouseNode))
            {
                string house = node is HouseNode ? node.id : node.parentId;
                var floor = doc.Children(house).OfType<HouseFloorNode>().FirstOrDefault(f => f.index == part.OwningFloorIndex);
                if (floor != null) return floor.id;
            }
            if (hit.collider)
            {
                var wallFloor = HouseWallPlacement.FloorAtWall(doc, hit);
                if (!string.IsNullOrEmpty(wallFloor)) return wallFloor;
            }
            for (; node != null; node = doc.Find(node.parentId))
                if (node is GroupNode || handlers.Any(h => h.CanAddChildren(node))) return node.id;
            return "";
        }

        internal string ParentForMount(Transform support, Transform first = null)
        {
            var parent = ParentForSurface(support, default);
            return parent.Length == 0 && first ? ParentForSurface(first, default) : parent;
        }

    }
}
