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
        readonly Func<string,BuildingDefinition> definitionFor;
        internal static bool IsCurtainHost(BuildingDefinition d) =>
            d is BuildingItemDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } && !d.HasTag("curtain");

        internal static bool TryCurtainFit(BuildingDefinition fabric, BuildingDefinition host, ItemNode window,
            out Vector3 position, out Vector3 size)
        {
            position = window.transform.position;
            size = window.dimensions * window.transform.scale;
            if (!IsCurtainHost(host) || fabric is not BuildingItemDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } source)
                return false;
            var target = (BuildingItemDefinition)host;
            var rail = Vector3.Scale(size,target.curtainRailCenter);
            size.x *= target.curtainRailWidth / source.curtainRailWidth;
            size.y *= target.curtainDrop / source.curtainDrop;
            position += Quaternion.Euler(0,window.transform.yaw,0) * (rail - Vector3.Scale(size,source.curtainRailCenter));
            return true;
        }

        internal static void RestoreCurtainFits(BuildingDocument doc, Func<string,BuildingDefinition> definitionFor)
        {
            foreach (var curtain in doc.nodes.OfType<ItemNode>())
            {
                if (curtain.curtainWindowId == null) continue;
                if (doc.Find(curtain.curtainWindowId) is ItemNode window &&
                    TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out var size))
                    ApplyCurtainFit(curtain,window,position,size);
                else curtain.ReleaseCurtain();
            }
        }

        void FitCurtain(ItemNode curtain, ItemNode window)
        {
            if (TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out var size))
                ApplyCurtainFit(curtain,window,position,size);
        }

        static void ApplyCurtainFit(ItemNode curtain, ItemNode window, Vector3 position, Vector3 size)
        {
            curtain.curtainWindowId = window.id;
            curtain.parentId = window.parentId;
            curtain.transform.position = position;
            curtain.transform.yaw = window.transform.yaw;
            curtain.dimensions = size / curtain.transform.scale;
        }

        void SnapCurtain(BuildingDocument doc, ItemNode curtain, Vector3 freeSize, string exclude = null)
        {
            ItemNode best = null;
            float distance = .35f * .35f;
            foreach (var node in doc.nodes)
            {
                if (node is not ItemNode window || window.id == exclude || window.parentId != curtain.parentId) continue;
                if (!TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out _)) continue;
                float d = (position - curtain.transform.position).sqrMagnitude;
                if (d > distance) continue;
                best = window;
                distance = d;
            }
            if (best == null) return;
            curtain.freeCurtainDimensions = freeSize;
            FitCurtain(curtain,best);
        }

        internal void ResolveCurtains(BuildingDocument doc)
        {
            foreach (var curtain in doc.nodes.OfType<ItemNode>())
            {
                if (!curtain.HasCurtains && curtain.curtainWindowId == null) continue;
                var old = session.Document.Find(curtain.id) as ItemNode;
                bool moved = old != null && (old.transform.position != curtain.transform.position || old.parentId != curtain.parentId);
                if (curtain.curtainWindowId is {} host)
                {
                    if (doc.Find(host) is ItemNode window && TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var anchor,out _) &&
                        (!moved || (curtain.parentId == window.parentId &&
                        (curtain.transform.position - anchor).sqrMagnitude <= .5f * .5f)))
                    {
                        FitCurtain(curtain,window);
                        continue;
                    }
                    curtain.ReleaseCurtain();
                    if (moved) SnapCurtain(doc,curtain,curtain.dimensions,host);
                }
                else if (moved) SnapCurtain(doc,curtain,curtain.dimensions);
            }
        }

        internal BuildingLayoutCommands(BuildingSession session, BuildingEditorFactory<SpecialBuildingHandler> editors,
            Func<BuildingDefinition,bool> available, Func<BuildingDocument,PathAnchorResolver> resolveAnchors, Transform content, Func<string,BuildingDefinition> definitionFor)
        {
            this.session = session;
            this.editors = editors;
            this.available = available;
            this.resolveAnchors = resolveAnchors;
            this.content = content;
            this.definitionFor = definitionFor;
        }

        // The snapshot is in placement-local space. Each click creates new node IDs, including
        // for children such as the ladder belonging to a pool or the furniture in a preset.
        internal sealed class PlacementCopy
        {
            readonly BuildingDocument sample = new();
            readonly string rootId;
            internal readonly Vector3 Size;
            internal readonly float Heading;

            internal PlacementCopy(BuildingDocument document, BuildingNode root, PathAnchorResolver anchors)
            {
                rootId = root.id;
                var origin = document.World(rootId);
                Heading = root is AreaNode area ? area.heading : origin.Yaw;
                Size = root is ItemNode item ? (item.curtainWindowId == null ? item.dimensions : item.freeCurtainDimensions) * item.transform.scale : Vector3.one;
                var ids = document.SubtreeIds(rootId);
                foreach (var id in ids)
                {
                    var source = document.Require(id);
                    var node = source.Copy();
                    if (id == rootId) node.parentId = "";
                    if (node is BoardwalkNode path)
                    {
                        List<Vector3> resolved = null;
                        for (int i=0;i<path.points.Count;i++)
                        {
                            var knot = path.points[i];
                            if (knot.target == null || ids.Contains(knot.target.targetId)) continue;
                            resolved ??= anchors.LocalPoints((BoardwalkNode)source);
                            knot.position = resolved[i];
                            knot.target = null;
                        }
                    }
                    if (node is ItemNode { hammockEnds: {} ends })
                        for (int i=0;i<ends.Length;i++)
                            if (!ids.Contains(ends[i].nodeId))
                            {
                                ends[i].nodeId = null;
                                ends[i].environmentPath = null;
                            }
                    Move(node,origin.Position,Vector3.zero,-Heading);
                    sample.nodes.Add(node);
                }
            }

            static void Move(BuildingNode node,Vector3 from,Vector3 to,float yaw)
            {
                var rotation = Quaternion.Euler(0,yaw,0);
                if (node is SpatialNode spatial)
                {
                    spatial.transform.position = to + rotation * (spatial.transform.position-from);
                    spatial.transform.yaw = Mathf.Repeat(spatial.transform.yaw+yaw,360f);
                }
                if (node is AreaNode area) area.heading = Mathf.Repeat(area.heading+yaw,360f);
                if (node is ItemNode { hammockEnds: {} ends })
                    for (int i=0;i<ends.Length;i++)
                        if (ends[i].worldPoint is Vector3 point) ends[i].worldPoint = to + rotation * (point-from);
            }

            internal BuildingDocument Instantiate(string parent,Vector3 position,float yaw,Vector3 size,HammockEnd[] ends,out BuildingNode root)
            {
                var result = new BuildingDocument();
                var ids = sample.nodes.ToDictionary(n=>n.id,n=>Guid.NewGuid().ToString("N"));
                foreach (var node in sample.nodes)
                {
                    var copy = BuildingSession.CopyWithIds(node,ids);
                    Move(copy,Vector3.zero,position,yaw);
                    result.nodes.Add(copy);
                }
                root = result.Require(ids[rootId]);
                root.parentId = parent ?? "";
                if (root is ItemNode item)
                {
                    if (!size.Equals(Size)) item.dimensions = size / item.transform.scale;
                    item.openings = Array.Empty<Opening>();
                    if (ends != null) item.hammockEnds = (HammockEnd[])ends.Clone();
                }
                return result;
            }
        }

        internal string Place(BuildingDefinition definition, string parent, Vector3 position, float placementYaw, HammockEnd[] ends,Vector3? dimensions=null,PlacementCopy template=null)
        {
            PreparePlacement(definition,parent, ref position, ends);
            if(definition is BuildingItemDefinition pair && pair.pairedWindow && pair.pairedCurtain)
            {
                var window=CreateItem(pair.pairedWindow,parent,position,placementYaw,null);
                var curtain=CreateItem(pair.pairedCurtain,parent,position,placementYaw,null);
                window.dimensions=curtain.dimensions=dimensions ?? Vector3.one;
                curtain.freeCurtainDimensions=curtain.dimensions;
                FitCurtain(curtain,window);
                session.Execute(pair.displayName,doc=>{
                    doc.nodes.Add(window);doc.nodes.Add(curtain);
                    ConfigureItem(doc,window,pair.pairedWindow);
                    ConfigureItem(doc,curtain,pair.pairedCurtain);
                });
                return window.id;
            }
            if (template != null && definition is BuildingItemDefinition repeated)
            {
                var parts = template.Instantiate(parent,position,placementYaw,dimensions ?? template.Size,ends,out var root);
                if (root is ItemNode copiedCurtain && repeated.HasTag("curtain")) SnapCurtain(session.Document,copiedCurtain,template.Size / copiedCurtain.transform.scale);
                if (parts.nodes.Count == 1 && root is ItemNode leaf && !leaf.IsPool && session.CanEditLeaf)
                {
                    ConfigureItem(session.Document,leaf,repeated);
                    session.EditLeaf(leaf,true);
                }
                else session.Execute(definition.displayName,doc=>{
                    doc.nodes.AddRange(parts.nodes);
                    if (root is ItemNode itemRoot) ConfigureItem(doc,itemRoot,repeated);
                });
                return root.id;
            }
            string createdId = null;
            if (definition is BuildingItemDefinition item)
            {
                if (item.prefab.TryGetComponent<FurnishedBuildingPreset>(out var preset))
                {
                    session.Execute(definition.displayName, doc => createdId = preset.Place(doc,item,parent,position,placementYaw,out _));
                    return createdId;
                }
                var node = CreateItem(item,parent,position,placementYaw,ends);
                node.dimensions=dimensions ?? Vector3.one;
                if (item.HasTag("curtain")) SnapCurtain(session.Document,node,Vector3.one);
                if (session.CanEditLeaf && !node.IsPool)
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
                        var existing=target.Document.nodes.Select(n=>n.id).ToHashSet();
                        createdId = handler.Create(target, definition.id, parent, position);
                        target.Execute("设置朝向", doc =>
                        {
                            var rotation = Quaternion.Euler(0, placementYaw, 0);
                            foreach (var part in doc.nodes.OfType<SpatialNode>().Where(n => !existing.Contains(n.id) || doc.IsInside(n.id, createdId) ||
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
        internal void PlaceWalkIn(BuildingDefinition definition,string parent,Vector3 position,float yaw,HammockEnd[] ends,Vector3? dimensions=null)
        {
            if (!(definition is BuildingItemDefinition item) || item.pairedWindow || item.prefab.TryGetComponent<FurnishedBuildingPreset>(out _))
            {
                Place(definition,parent,position,yaw,ends,dimensions);
                return;
            }
            PreparePlacement(definition,parent,ref position,ends);
            var node = CreateItem(item,parent,position,yaw,ends);
            node.dimensions=dimensions ?? Vector3.one;
            if (item.HasTag("curtain")) SnapCurtain(session.Document,node,Vector3.one);
            ConfigureItem(session.Document,node,item);
            session.AppendForSave(node);
        }

        internal bool IsWallFixture(BuildingDefinition definition,string parent) => definition && definition.HasTag("wall-mounted") && session.Document.Find(parent) is HouseFloorNode {index:>=0};

        void PreparePlacement(BuildingDefinition definition,string parent, ref Vector3 position, HammockEnd[] ends)
        {
            if(!available(definition)||!definition.canCreateDirectly)throw new InvalidOperationException("Item cannot be created: "+definition?.id);
            var tool = definition.PlacementTool;
            if (tool == null)
            {
                if(definition.id!=ItemNode.UnderseaPlatformId && !IsWallFixture(definition,parent)) position.y=PlacementHeight(position,0f);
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
            var node=new ItemNode { id = Guid.NewGuid().ToString("N"), itemId = definition.id,
                parentId = parent ?? "",
                transform = new NodeTransform { position = position, yaw = Mathf.Repeat(yaw,360f) },
                hammockEnds = ends == null ? null : (HammockEnd[])ends.Clone() };
            if(definition.id==PoolAssembly.Ladder){node.ladderStart=PoolAssembly.LadderFoot;node.ladderLanding=Vector3.zero;}
            return node;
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
            if (session.CanEditLeaf && session.Document.Find(id) is ItemNode leaf && !leaf.IsPool && session.Document.IsIndependentLeaf(id))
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
