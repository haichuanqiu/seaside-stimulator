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
            .Where(d => !(d is HouseBlockDefinition) && Available(d));

        string IWalkConstruction.Place(Ray aim, Transform actor, BuildingDefinition definition, ref Transform first, ref Vector3 local)
        {
            if (editing || Session == null || !actor || !Available(definition) || !definition.canCreateDirectly)
                return "当前无法摆放";

            var eye = aim.origin;
            string parent = "";
            float yaw = 0;
            Vector3 point;
            HammockEnd[] ends = null;
            const float reach = 12f;
            if (BuildingLayoutCommands.SuspendedItem(definition.id))
            {
                if (!PickSurface(aim, out var support, out var anchor) || Vector3.Distance(eye,anchor)>reach)
                    return "请瞄准附近的树干或木棍";
                if (definition.id == "hammock")
                {
                    if (!first) { first = support; local = support.InverseTransformPoint(anchor); return "点击第二个挂点"; }
                    var a = first.TransformPoint(local);
                    if (Vector3.Distance(a,anchor)<.25f) return "两个挂点太近";
                    point = (a+anchor)*.5f;
                    ends = new[]{Mounts.DescribeEnd(first,a,point),Mounts.DescribeEnd(support,anchor,point)};
                }
                else
                {
                    if (!TryChairDrop(anchor,out var drop)) return "挂点下方空间不足";
                    point = anchor - Vector3.up*drop;
                    var end = Mounts.DescribeEnd(support,anchor,point);
                    end.fallback = content.InverseTransformPoint(anchor);
                    ends = new[]{end};
                }
                parent = Layout.ParentForMount(support, definition.id == "hammock" ? first : null);
            }
            else
            {
                if (!TryPlacementPose(definition,aim,ref parent,out point,out yaw,out var reason,out _,actor))
                    return reason ?? "请瞄准可摆放的表面";
                if (Vector3.Distance(eye,point)>reach) return "距离太远，请靠近一些";
            }

            string result = CommitWalkEdit(() => Layout.Place(definition,parent,point,yaw,ends), placingNewNodes: true);
            if (result != null) return result;
            first = null;
            return "已摆放";
        }

        string IWalkConstruction.DemolitionTarget(Ray ray, Transform actor, out string name)
        {
            name = null;
            if (!actor || editing || Session == null) return null;

            if (!TryPlacementHit(ray,out var hit,actor) || hit.distance > 12f) return null;
            var view = hit.collider.GetComponentInParent<NodeView>();
            if (!view || !content || !view.transform.IsChildOf(content)) return null;
            var id = SelectableNodeId(view.Id);
            if (Session.Document.Find(id) is not SpatialNode target) return null;
            name = target.name;
            return id;
        }

        string IWalkConstruction.Demolish(string id)
        {
            if (editing || Session?.Document.Find(id) is not SpatialNode node) return "目标已改变";
            string error = CommitWalkEdit(() => Layout.Remove(id));
            return error ?? "已拆除 " + node.name;
        }

        bool syncNewNodesOnly;

        string CommitWalkEdit(Action edit, bool placingNewNodes = false, IslandSaveAttachment attachment = null)
        {
            int before = Session.StateId;
            try
            {
                syncNewNodesOnly = placingNewNodes;
                edit();
                syncNewNodesOnly = false;
                Save(attachment);
                return null;
            }
            catch (Exception e)
            {
                syncNewNodesOnly = placingNewNodes;
                if (Session.StateId != before && Session.CanUndo) Session.Undo();
                return e.Message;
            }
            finally { syncNewNodesOnly = false; }
        }
    }
}
