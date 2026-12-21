using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor : IWalkConstruction
    {
        IEnumerable<BuildingDefinition> IWalkConstruction.BackpackCatalog => catalog.Creatable
            .Where(d => d.CanPlaceFromHandbook && Available(d));

        string IWalkConstruction.Place(Ray aim, Transform actor, BuildingDefinition definition, ref Transform first, ref Vector3 local)
        {
            if (editing || Session == null || !actor || !Available(definition) || !definition.canCreateDirectly)
                return GameText.Get("IslandBuildingEditor.WalkPlacement.Place");

            if (HandlerFor(definition.id) is IWalkPointPlacementTool custom)
                return custom.PickWalkPoint(definition, aim, actor, ref first, ref local);

            var eye = aim.origin;
            string parent = "";
            float yaw = 0;
            Vector3 point;
            Vector3 dimensions=Vector3.one;
            SuspensionAnchor[] ends = null;
            const float reach = 12f;
            if (definition.PlacementTool is { RequiredSupports: > 0 } tool)
            {
                if (!PickSurface(aim, out var support, out var anchor) || Vector3.Distance(eye,anchor)>reach)
                    return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.2");
                if (tool.RequiredSupports == 2)
                {
                    if (!first) { first = support; local = support.InverseTransformPoint(anchor); return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.3"); }
                    var a = first.TransformPoint(local);
                    if (Vector3.Distance(a,anchor)<.25f) return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.4");
                    point = (a+anchor)*.5f;
                    ends = new[]{Mounts.DescribeEnd(first,a,point),Mounts.DescribeEnd(support,anchor,point)};
                }
                else
                {
                    if (!TrySingleDrop(tool,anchor,out var drop)) return tool is RattanPendant ? tool.Hint : GameText.Get("IslandBuildingEditor.WalkPlacement.Place.5");
                    point = anchor - Vector3.up*drop;
                    yaw = FacingPlayer(actor, point);
                    var end = Mounts.DescribeEnd(support,anchor,point);
                    end.fallback = content.InverseTransformPoint(anchor);
                    ends = new[]{end};
                }
                parent = Layout.ParentForMount(support, tool.RequiredSupports == 2 ? first : null);
            }
            else
            {
                if (!TryPlacementPose(definition,aim,ref parent,out point,out yaw,out var reason,out _,actor,out dimensions))
                    return reason ?? GameText.Get("IslandBuildingEditor.WalkPlacement.Place.6");
                if (Vector3.Distance(eye,point)>reach) return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.7");
            }

            if (definition is BuildingItemDefinition item && !Session.Document.PlacementHeading(parent).HasValue)
                yaw += item.walkPlacementYawOffset;
            string result = CommitWalkEdit(() => Layout.PlaceWalkIn(definition,parent,point,yaw,ends,dimensions), placingNewNodes: true, appendPlacement: true);
            if (result != null) return result;
            first = null;
            return GameText.Get("IslandBuildingEditor.WalkPlacement.Place.8");
        }

        internal string FinishWalkPlacement(BuildingDefinition definition, string parent, Vector3 point, float yaw = 0f) =>
            CommitWalkEdit(() => Layout.PlaceWalkIn(definition, parent, point, yaw, null),
                placingNewNodes: true, appendPlacement: true);

        string IWalkConstruction.DemolitionTarget(Ray ray, Transform actor, out string name)
        {
            name = null;
            if (!actor || editing || Session == null) return null;

            bool solid=TryPlacementHit(ray,out var hit,actor) && hit.distance<=12f;
            var view=PickBorderPlant(ray,solid?hit.distance:12f);
            if(!view && solid) view=hit.collider.GetComponentInParent<NodeView>();
            if (!view || !content || !view.transform.IsChildOf(content)) return null;
            var id = SelectableNodeId(view.Id);
            if (Session.Document.Find(id) is not SpatialNode target) return null;
            name = DisplayName(target);
            return id;
        }

        string IWalkConstruction.Demolish(string id)
        {
            if (editing || Session?.Document.Find(id) is not SpatialNode node) return GameText.Get("IslandBuildingEditor.WalkPlacement.Demolish");
            var doc = Session.Document;
            // Structural removals can detach path endpoints or change an owning building.
            bool isolated = node is ItemNode && string.IsNullOrEmpty(node.parentId) && doc.IsIndependentLeaf(id);
            string error = CommitWalkEdit(() => Layout.Remove(id), isolated, deferSave: true, removedItem: isolated ? node as ItemNode : null);
            return error ?? GameText.Get("IslandBuildingEditor.WalkPlacement.Demolish.2") + DisplayName(node);
        }

        bool syncNewNodesOnly;
        HashSet<string> walkPlacementIds;

        string CommitWalkEdit(Action edit, bool placingNewNodes = false, IslandSaveAttachment attachment = null, bool appendPlacement = false, bool deferSave = false, ItemNode removedItem = null)
        {
            int before = Session.StateId;
            if (appendPlacement) walkPlacementIds = new HashSet<string>();
            try
            {
                syncNewNodesOnly = placingNewNodes;
                edit();
                syncNewNodesOnly = false;
                var singleItem = before == savedState ? removedItem ?? Session.Document.Find(Session.PendingAppendId) as ItemNode : null;
                Save(attachment, viewsSynchronized: true, background: appendPlacement || deferSave, singleItem: singleItem);
                return null;
            }
            catch (Exception e)
            {
                walkPlacementIds = null;
                syncNewNodesOnly = placingNewNodes;
                if (!Session.RollbackAppend() && Session.StateId != before && Session.CanUndo) Session.Undo();
                return e.Message;
            }
            finally { syncNewNodesOnly = false; walkPlacementIds = null; }
        }
    }
}
