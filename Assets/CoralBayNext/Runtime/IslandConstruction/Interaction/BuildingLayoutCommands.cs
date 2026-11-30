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
        readonly BuildingEditorFactory<SpecialBuildingHandler> editors;
        readonly Func<BuildingDefinition,bool> available;
        readonly Func<BuildingDocument,PathAnchorResolver> resolveAnchors;
        readonly Transform content;

        internal BuildingLayoutCommands(BuildingSession session, BuildingEditorFactory<SpecialBuildingHandler> editors,
            Func<BuildingDefinition,bool> available, Func<BuildingDocument,PathAnchorResolver> resolveAnchors, Transform content)
        {
            this.session = session;
            this.editors = editors;
            this.available = available;
            this.resolveAnchors = resolveAnchors;
            this.content = content;
        }

        internal string Place(BuildingDefinition definition, string parent, Vector3 position, float placementYaw, HammockEnd[] ends)
        {
            PreparePlacement(definition, ref position, ends);
            string createdId = null;
            if (definition is BuildingItemDefinition item)
            {
                if (item.prefab.TryGetComponent<FurnishedBuildingPreset>(out var preset))
                {
                    session.Execute(definition.displayName, doc => createdId = preset.Place(doc,item,parent,position,placementYaw,out _));
                    return createdId;
                }
                var node = CreateItem(item,parent,position,placementYaw,ends);
                if (session.CanEditLeaf)
                {
                    ConfigureItem(session.Document,node,item);
                    session.EditLeaf(node,true);
                }
                else session.Execute("放置物品", doc =>
                {
                    doc.nodes.Add(node);
                    ConfigureItem(doc,node,item);
                });
                createdId = node.id;
            }
            else
            {
                var handler=editors.For(definition.NodeKind);
                if(!handler)throw new InvalidOperationException("Special building handler is not configured: "+definition.id);
                void Create(BuildingSession target)
                {
                    if (Mathf.Abs(placementYaw) < .0001f)
                        createdId=handler.Create(target,definition.id,parent,position);
                    else target.Transaction("放置建筑", () =>
                    {
                        createdId = handler.Create(target, definition.id, parent, position);
                        target.Execute("设置朝向", doc =>
                        {
                            var rotation = Quaternion.Euler(0, placementYaw, 0);
                            foreach (var part in doc.nodes.OfType<SpatialNode>().Where(n => doc.IsInside(n.id, createdId) ||
                                (n is BoardwalkNode { curve: OffsetBezierPath fitted } && fitted.edgeHostId == createdId)))
                            {
                                part.transform.position = position + rotation * (part.transform.position - position);
                                part.transform.yaw = Mathf.Repeat(part.transform.yaw + placementYaw, 360f);
                            }
                        });
                    });
                }
                if (session.CanEditLeaf && string.IsNullOrEmpty(parent) && !handler.RequiresPlacementDocument) session.CreateAssembly(Create);
                else Create(session);
            }
            return createdId;
        }
        internal void PlaceWalkIn(BuildingDefinition definition,string parent,Vector3 position,float yaw,HammockEnd[] ends)
        {
            if (!(definition is BuildingItemDefinition item) || item.prefab.TryGetComponent<FurnishedBuildingPreset>(out _))
            {
                Place(definition,parent,position,yaw,ends);
                return;
            }
            PreparePlacement(definition,ref position,ends);
            var node = CreateItem(item,parent,position,yaw,ends);
            ConfigureItem(session.Document,node,item);
            session.AppendForSave(node);
        }

        void PreparePlacement(BuildingDefinition definition, ref Vector3 position, HammockEnd[] ends)
        {
            if(!available(definition)||!definition.canCreateDirectly)throw new InvalidOperationException("Item cannot be created: "+definition?.id);
            var tool = definition.PlacementTool;
            if (tool == null)
            {
                if(definition.id!=ItemNode.UnderseaPlatformId) position.y=PlacementHeight(position,0f);
            }
            else if ((ends?.Length ?? 0) != tool.RequiredSupports) throw new InvalidOperationException(tool.Hint);
        }

        internal float PlacementHeight(Vector3 point, float minimum)
        {
            if (point.y >= minimum) return point.y;
            // A dry floor inside submerged glazing is a valid furniture surface.
            return content && WalkDryVolume.Contains(content.gameObject.scene,point + Vector3.up*.05f)
                ? point.y : minimum;
        }

        static ItemNode CreateItem(BuildingItemDefinition definition,string parent,Vector3 position,float yaw,HammockEnd[] ends)
        {
            return new ItemNode { id = Guid.NewGuid().ToString("N"), itemId = definition.id,
                name = definition.displayName, parentId = parent ?? "",
                transform = new NodeTransform { position = position, yaw = Mathf.Repeat(yaw,360f) },
                hammockEnds = ends == null ? null : (HammockEnd[])ends.Clone() };
        }

        internal string AddAttachedItem(BuildingDocument doc, BuildingItemDefinition definition, string parent,
            Vector3 position, float yaw, out string entranceId)
        {
            if (definition.prefab.TryGetComponent<FurnishedBuildingPreset>(out var preset))
                return preset.Place(doc,definition,parent,position,yaw,out entranceId);
            var node = CreateItem(definition,parent,position,yaw,null);
            doc.nodes.Add(node);
            ConfigureItem(doc,node,definition);
            return entranceId = node.id;
        }
        void ConfigureItem(BuildingDocument doc,ItemNode item,BuildingItemDefinition definition)
        {
            SetOpenings(doc,item,definition);
        }

        internal void Remove(string id)
        {
            if (session.CanEditLeaf && session.Document.Find(id) is ItemNode leaf && session.Document.IsIndependentLeaf(id))
            {
                session.EditLeaf(leaf,false);
                return;
            }
            var indexed = session.CanEditLeaf ? session.Document : null;
            var subtree = indexed?.SubtreeIds(id);
            if (subtree != null)
            {
                var attached = subtree.SelectMany(indexed.ReferencingNodes).Distinct().Select(indexed.Require)
                    .OfType<BoardwalkNode>().Where(rail => rail.curve is OffsetBezierPath { fittedToEdge:true } fit &&
                        subtree.Contains(fit.edgeHostId)).ToArray();
                foreach (var rail in attached) subtree.UnionWith(indexed.SubtreeIds(rail.id));
            }
            if (subtree != null && string.IsNullOrEmpty(indexed.Require(id).parentId) &&
                subtree.Select(indexed.Require).All(n => string.IsNullOrEmpty(n.parentId) || subtree.Contains(n.parentId)) &&
                !subtree.SelectMany(indexed.ReferencingNodes).Any(key=>!subtree.Contains(key)))
            {
                session.EditAssembly(subtree.Select(indexed.Require).ToArray(),false);
                return;
            }
            var pathIds = subtree?.SelectMany(indexed.ReferencingNodes).Distinct().Where(key =>
                !subtree.Contains(key) && indexed.Find(key) is BoardwalkNode).ToArray();
            session.Execute("删除物品", document => RemoveFromDocument(document,id,subtree,pathIds));
        }

        internal void RemoveFromDocument(BuildingDocument document,string id,HashSet<string> subtree=null,string[] pathIds=null)
        {
            document.Require(id);
            var removed = subtree ?? new HashSet<string>(document.nodes.Where(n => n.id == id || document.IsInside(n.id, id)).Select(n => n.id));
            if (subtree == null)
            {
                foreach (var rail in document.nodes.OfType<BoardwalkNode>().Where(rail =>
                    rail.curve is OffsetBezierPath { fittedToEdge:true } fit && removed.Contains(fit.edgeHostId)))
                    removed.UnionWith(document.SubtreeIds(rail.id));
            }
            var resolver = resolveAnchors(document);
            var detached = new List<(BoardwalkPointData point, Vector3 position)>();
            foreach (var path in pathIds == null ? document.nodes.OfType<BoardwalkNode>() : pathIds.Select(key => (BoardwalkNode)document.Require(key)))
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
            document.RemoveNodes(removed);

        }
        internal void RecordOpenings(string itemId, BuildingItemDefinition definition)
        {
            if (!definition.HasTag("wall-mounted") || !definition.prefab) return;
            session.Execute("记录开口",doc => SetOpenings(doc,(ItemNode)doc.Require(itemId),definition));
        }

        static void SetOpenings(BuildingDocument doc,ItemNode item,BuildingItemDefinition definition)
        {
            if (!definition.HasTag("wall-mounted") || !definition.prefab) return;
            for (var parent = doc.Find(item.parentId); parent != null; parent = doc.Find(parent.parentId))
                if (parent is HouseNode)
                {
                    item.openings = definition.prefab.GetComponentsInChildren<RuntimeNegativeSpace>(true)
                        .Where(c => c.volume).Select(c => new Opening { center = c.volume.center, size = c.volume.size }).ToArray();
                    return;
                }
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
                if (node is GroupNode || editors.For(node.Type)?.CanAddChildren(node) == true) return node.id;
            return "";
        }

        internal string ParentForMount(Transform support, Transform first = null)
        {
            var parent = ParentForSurface(support, default);
            return parent.Length == 0 && first ? ParentForSurface(first, default) : parent;
        }

    }
}
