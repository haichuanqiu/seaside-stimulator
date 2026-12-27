using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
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
        internal readonly CurtainPlacement Curtains;

        internal BuildingLayoutCommands(BuildingSession session, BuildingEditorFactory<SpecialBuildingHandler> editors,
            Func<BuildingDefinition,bool> available, Func<BuildingDocument,PathAnchorResolver> resolveAnchors, Transform content, Func<string,BuildingDefinition> definitionFor)
        {
            this.session = session;
            this.editors = editors;
            this.available = available;
            this.resolveAnchors = resolveAnchors;
            this.content = content;
            this.definitionFor = definitionFor;
            Curtains = new CurtainPlacement(session,definitionFor);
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
                Size = root is ItemNode item ? (item.Get<CurtainPart>()?.windowId == null ? item.dimensions : item.RequirePart<CurtainPart>().freeDimensions) * item.transform.scale : Vector3.one;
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
                    if (node is ItemNode suspended && suspended.Get<SuspensionPart>()?.ends is {} ends)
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
                if (node is ItemNode suspended && suspended.Get<SuspensionPart>()?.ends is {} ends)
                    for (int i=0;i<ends.Length;i++)
                        if (ends[i].worldPoint is Vector3 point) ends[i].worldPoint = to + rotation * (point-from);
            }

            internal BuildingDocument Instantiate(string parent,Vector3 position,float yaw,Vector3 size,SuspensionAnchor[] ends,out BuildingNode root)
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
                    if (ends != null) item.Ensure<SuspensionPart>().ends = (SuspensionAnchor[])ends.Clone();
                }
                return result;
            }
        }

        internal string Place(BuildingDefinition definition, string parent, Vector3 position, float placementYaw, SuspensionAnchor[] ends,Vector3? dimensions=null,PlacementCopy template=null,WorkshopForm form=WorkshopForm.Default)
        {
            if(WorkshopForms.IsCourt(form))
            {
                if(session.Document.Find(parent) is not ItemNode deck || !deck.Has<PlatformPart>())
                    throw new InvalidOperationException("请放在海上平台上");
                string terrace=null;
                session.Execute(WorkshopForms.Label(form),doc=>
                    terrace=SunkenTerrace.Add(doc,definitionFor,form,parent,position,placementYaw));
                return terrace;
            }
            if(form!=WorkshopForm.Default)
            {
                string root=null;
                session.Transaction(WorkshopForms.Label(form),()=>{
                    root=Place(definition,parent,position,placementYaw,ends,dimensions,template);
                    session.Execute(WorkshopForms.Label(form),doc=>WorkshopForms.Apply(doc,root,form));
                });
                return root;
            }
            PreparePlacement(definition,parent, ref position, ends);
            if(definition is CurtainFixtureDefinition pair && pair.pairedWindow && pair.pairedCurtain)
            {
                var window=CreateItem(pair.pairedWindow,parent,position,placementYaw,null);
                var curtain=CreateItem(pair.pairedCurtain,parent,position,placementYaw,null);
                window.dimensions=curtain.dimensions=dimensions ?? Vector3.one;
                curtain.RequirePart<CurtainPart>().freeDimensions=curtain.dimensions;
                Curtains.FitCurtain(curtain,window);
                session.Execute(pair.displayName,doc=>{
                    doc.nodes.Add(window);doc.nodes.Add(curtain);
                });
                return window.id;
            }
            if (template != null && definition is BuildingItemDefinition)
            {
                var parts = template.Instantiate(parent,position,placementYaw,dimensions ?? template.Size,ends,out var root);
                if (root is ItemNode copiedCurtain && copiedCurtain.Has<CurtainPart>()) Curtains.SnapCurtain(session.Document,copiedCurtain,template.Size / copiedCurtain.transform.scale);
                if (parts.nodes.Count == 1 && root is ItemNode leaf && !leaf.Has<PoolPart>() && session.CanEditLeaf)
                {
                    session.EditLeaf(leaf,true);
                }
                else session.Execute(definition.displayName,doc=>{
                    doc.nodes.AddRange(parts.nodes);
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
                node.dimensions=dimensions ?? item.PlacementDimensions;
                if (item.Includes<CurtainPart>()) Curtains.SnapCurtain(session.Document,node,item.PlacementDimensions);
                if (session.CanEditLeaf && !node.Has<PoolPart>())
                {
                    session.EditLeaf(node,true);
                }
                else session.Execute(GameText.Get("BuildingLayoutCommands.Place"), doc =>
                {
                    doc.nodes.Add(node);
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
                    else target.Transaction(GameText.Get("BuildingLayoutCommands.Place.2"), () =>
                    {
                        var existing=target.Document.nodes.Select(n=>n.id).ToHashSet();
                        createdId = handler.Create(target, definition.id, parent, position);
                        target.Execute(GameText.Get("BuildingLayoutCommands.Place.3"), doc =>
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
        internal void PlaceWalkIn(BuildingDefinition definition,string parent,Vector3 position,float yaw,SuspensionAnchor[] ends,Vector3? dimensions=null)
        {
            if (!(definition is BuildingItemDefinition item) || (item is CurtainFixtureDefinition pair && pair.pairedWindow) || item.prefab.TryGetComponent<FurnishedBuildingPreset>(out _))
            {
                Place(definition,parent,position,yaw,ends,dimensions);
                return;
            }
            PreparePlacement(definition,parent,ref position,ends);
            var node = CreateItem(item,parent,position,yaw,ends);
            node.dimensions=dimensions ?? item.PlacementDimensions;
            if (item.Includes<CurtainPart>()) Curtains.SnapCurtain(session.Document,node,item.PlacementDimensions);
            session.AppendForSave(node);
        }

        internal bool IsWallFixture(BuildingDefinition definition,string parent) => definition && definition.HasTag("wall-mounted") && session.Document.Find(parent) is HouseFloorNode {index:>=0};

        void PreparePlacement(BuildingDefinition definition,string parent, ref Vector3 position, SuspensionAnchor[] ends)
        {
            if(!available(definition)||!definition.canCreateDirectly)throw new InvalidOperationException("Item cannot be created: "+definition?.id);
            var tool = definition.PlacementTool;
            if (tool == null)
            {
                position.y=PlacementHeight(definition,parent,position);
            }
            else if ((ends?.Length ?? 0) != tool.RequiredSupports) throw new InvalidOperationException(tool.Hint);
        }

        internal const float PlatformThickness=.24f;
        internal static bool HasRaisedDeck(BuildingDefinition definition) =>
            definition is HouseDefinition or BoardwalkDefinition {SupportsEntrance:true} ||
            definition && definition.itemType=="sea-platform" && !definition.SubmergedPlacement;

        // Resolve the same world-space base for the cursor, the committed node
        // and the showroom. Only independent structures need ocean clearance.
        internal float PlacementHeight(BuildingDefinition definition,string parent,Vector3 point)
        {
            float sea=WalkWater.MeanSeaLevel;
            if(definition is ArrivalDockDefinition)return sea;
            if(!definition || definition.SubmergedPlacement || definition.PlacementTool!=null ||
                IsWallFixture(definition,parent))return point.y;
            if(point.y<sea && content && WalkDryVolume.Contains(content.gameObject.scene,point+Vector3.up*.05f))
                return point.y;
            if(string.IsNullOrEmpty(parent))
            {
                if(HasRaisedDeck(definition))
                {
                    float surface=definition is BoardwalkDefinition path ? path.Deck.TopHeight : PlatformThickness;
                    return Mathf.Max(point.y,sea+WalkWater.DeckFreeboard-surface);
                }
                if(definition.itemType=="pool")return Mathf.Max(point.y,sea+WalkWater.DeckFreeboard);
            }
            return Mathf.Max(point.y,sea);
        }

        static ItemNode CreateItem(BuildingItemDefinition definition,string parent,Vector3 position,float yaw,SuspensionAnchor[] ends)
        {
            var node=new ItemNode { id = Guid.NewGuid().ToString("N"), itemId = definition.id,
                parentId = parent ?? "",
                transform = new NodeTransform { position = position, yaw = Mathf.Repeat(yaw,360f) } };
            if (ends != null) node.AddPart(new SuspensionPart { ends = (SuspensionAnchor[])ends.Clone() });
            return definition.Initialize(node);
        }

        internal string AddAttachedItem(BuildingDocument doc, BuildingItemDefinition definition, string parent,
            Vector3 position, float yaw, out string entranceId)
        {
            if (definition.prefab.TryGetComponent<FurnishedBuildingPreset>(out var preset))
                return preset.Place(doc,definition,parent,position,yaw,out entranceId);
            // The bound path follows the socket height. Keep the berth at the waterline.
            if (definition is ArrivalDockDefinition) position.y = WalkWater.MeanSeaLevel;
            var node = CreateItem(definition,parent,position,yaw,null);
            doc.nodes.Add(node);
            return entranceId = node.id;
        }

        internal void Remove(string id)
        {
            if (session.CanEditLeaf && session.Document.Find(id) is ItemNode leaf && !leaf.Has<PoolPart>() && session.Document.IsIndependentLeaf(id))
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
            session.Execute(GameText.Get("BuildingLayoutCommands.Remove"), document => RemoveFromDocument(document,id,subtree,pathIds));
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
        internal string ParentForSurface(Transform surface, RaycastHit hit)
        {
            var view = surface ? surface.GetComponentInParent<NodeView>() : null;
            if (!view || !content || !view.transform.IsChildOf(content)) return "";
            var doc = session.Document;
            var node = doc.Find(view.Id);
            var floor = HousePlacement.SurfaceFloor(doc,node,surface,hit);
            if (!string.IsNullOrEmpty(floor)) return floor;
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
