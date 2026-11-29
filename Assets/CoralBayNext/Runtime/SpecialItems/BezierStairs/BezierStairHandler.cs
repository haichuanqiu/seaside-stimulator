using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairHandler : SpecialBuildingHandler, IWalkPointPlacementTool
    {
        public override string NodeKind => CoralBayNext.Model.Buildings.BezierStairNode.DefinitionId;
        public override string DefinitionId => BezierStairNode.DefinitionId;
        public override bool Supports(BuildingNode node) => node is BezierStairNode;
        public override bool IsEditing => UI is BezierStairEditorUI ui && ui.Editing;
        public override void CloseEditor() { if (UI is BezierStairEditorUI ui) ui.End(); }
        public override bool CanOpenInventory(BuildingNode node) => false;

        public override bool RequiresPlacementDocument => committing && (startAnchor != null || endAnchor != null);
        bool hasStart, committing;
        Vector3 start, finish;
        StairEdgeAnchor startAnchor, endAnchor;
        string startParent;
        Mesh previewCube;

        public override bool PreparePlacement(string definitionId, BuildingNode selected, ref string parentId)
        {
            if (definitionId == DefinitionId) hasStart = false;
            return true;
        }

        bool Locate(BezierStairDefinition definition, Vector2 pointer, bool highlight, out Vector3 point,
            out string parent, out StairEdgeAnchor anchor)
        {
            anchor = null;
            parent = "";
            bool surface = Owner.TryPlacementPose(definition, pointer, ref parent, out point, out _, out _, out _);
            if (!hasStart && surface && Owner.Session.Document.Find(parent) is HouseFloorNode) return true;
            if (Owner.TryPickCurveEdge(pointer, null, 16f * 16f, out var host, out var edge, out var range, out float t, attachment: true))
            {
                if (highlight) Owner.HighlightRailingEdge(edge, range);
                point = edge.WorldPoint(t);
                parent = "";
                anchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = t };
                return true;
            }
            if (!surface && hasStart)
            {
                var ray = Owner.sceneCamera.ScreenPointToRay(pointer);
                if (!new Plane(Vector3.up, start).Raycast(ray, out float distance)) return false;
                point = ray.GetPoint(distance);
                return true;
            }
            return surface;
        }

        internal void Preview(BezierStairDefinition definition, Vector2 pointer)
        {
            if (!Owner.PointerInWorld(pointer) ||
                !Locate(definition, pointer, true, out var point, out var parent, out var hoverAnchor)) return;
            if (!previewCube) previewCube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            void Draw(Vector3 center, Quaternion rotation, Vector3 size) =>
                Graphics.DrawMesh(previewCube, Matrix4x4.TRS(center, rotation, size), definition.treadMaterial,
                    0, Owner.sceneCamera);
            bool inside = !hasStart && Owner.Session.Document.Find(parent) is HouseFloorNode;
            if (!hasStart && !inside)
            {
                Draw(point, Quaternion.identity, new Vector3(.25f, .06f, .25f));
                return;
            }
            var origin = inside ? point : start;
            var points = inside ? IndoorPoints(Owner.Session.Document, (HouseFloorNode)Owner.Session.Document.Find(parent), point)
                : OutdoorPoints(point - start, startAnchor, hoverAnchor);
            BezierStairView.ForEachTread(points, 1f, inside, (a, b, run, last) =>
                Draw(origin + BezierStairView.Center(a, b), Quaternion.LookRotation(run),
                    new Vector3(1.5f, .2f, run.magnitude + .06f)));
        }

        internal void Pick(BezierStairDefinition definition, Vector2 pointer, bool repeat)
        {
            if (!Locate(definition, pointer, false, out var point, out var parent, out var anchor)) return;
            if (!hasStart)
            {
                if (Owner.Session.Document.Find(parent) is HouseFloorNode)
                {
                    Owner.FinishPointerPlacement(parent, point, 0, repeat);
                    return;
                }
                start = point;
                startParent = parent;
                startAnchor = anchor;
                hasStart = true;
                Owner.status.text = "移动鼠标选择楼梯终点，靠近平台边缘可吸附。点击确认，Esc 取消。";
                return;
            }
            if (Vector3.ProjectOnPlane(point - start, Vector3.up).sqrMagnitude < .04f)
            {
                Owner.status.text = "请将终点移离起点。";
                return;
            }
            finish = point;
            endAnchor = anchor;
            committing = true;
            try { Owner.FinishPointerPlacement(startParent, start, 0, repeat); }
            finally { committing = false; hasStart = false; }
        }

        Vector3[] IndoorPoints(BuildingDocument document, HouseFloorNode floor, Vector3 position)
        {
            var points = new BezierStairNode().points;
            var upper = document.Children(floor.parentId).OfType<HouseBlockNode>()
                .FirstOrDefault(block => block.floorIndex == floor.index + 1);
            if (upper != null && Owner.FindDefinition(upper.definitionId) is HouseBlockDefinition definition)
            {
                float landing = upper.transform.position.y + definition.wallBase * upper.dimensions.y * upper.transform.scale + .1f;
                float rise = landing - position.y;
                if (rise > 0f)
                    for (int i = 1; i < points.Length; i++) points[i].y *= rise / 3f;
            }
            return points;
        }

        string walkParent;
        StairEdgeAnchor walkStartAnchor;

        string IWalkPointPlacementTool.PickWalkPoint(BuildingDefinition definition, Ray ray, Transform actor,
            ref Transform first, ref Vector3 local)
        {
            string parent = "";
            if (!Owner.TryPlacementPose(definition, ray, ref parent, out var point, out _, out var reason, out _, actor))
                return reason ?? "请瞄准可放置的表面。";
            if (Vector3.Distance(ray.origin, point) > 12f) return "距离太远，请靠近一些。";
            if (!first && Owner.Session.Document.Find(parent) is HouseFloorNode)
                return Owner.FinishWalkPlacement(definition, parent, point) ?? "已放置。";

            var camera = actor.GetComponentInChildren<Camera>();
            StairEdgeAnchor anchor = null;
            if (camera && Owner.TryPickCurveEdge(camera.WorldToScreenPoint(point), null, 256f, out var host,
                out var edge, out _, out var t, camera, attachment: true) && Vector3.Distance(edge.WorldPoint(t), point) < 1f)
            {
                point = edge.WorldPoint(t);
                anchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = t };
            }
            if (!first)
            {
                first = Owner.transform;
                local = first.InverseTransformPoint(point);
                walkParent = parent;
                walkStartAnchor = anchor;
                return "瞄准楼梯终点，再点击一次。";
            }
            start = first.TransformPoint(local);
            var attached = Resolve(Owner.Session.Document, Owner.Anchors, walkStartAnchor);
            if (attached != null) start = attached.WorldPoint(walkStartAnchor.t);
            if (Vector3.ProjectOnPlane(point - start, Vector3.up).sqrMagnitude < .04f) return "请将终点移离起点。";
            finish = point;
            startAnchor = walkStartAnchor;
            endAnchor = anchor;
            committing = true;
            try
            {
                string error = Owner.FinishWalkPlacement(definition, walkParent, start);
                if (error != null) return error;
                first = null;
                return "已放置。";
            }
            finally { committing = false; }
        }

        Vector3[] OutdoorPoints(Vector3 end, StairEdgeAnchor first, StairEdgeAnchor last)
        {
            var chord = Vector3.ProjectOnPlane(end, Vector3.up);
            Vector3 Handle(StairEdgeAnchor anchor)
            {
                var edge = Resolve(Owner.Session.Document, Owner.Anchors, anchor);
                if (edge == null) return end / 3f;
                float delta = .001f / Mathf.Max(1, edge.SpanCount);
                var tangent = edge.WorldPoint(Mathf.Min(1f, anchor.t + delta))
                    - edge.WorldPoint(Mathf.Max(0f, anchor.t - delta));
                var normal = Vector3.Cross(Vector3.up, tangent).normalized;
                if (normal == Vector3.zero) return end / 3f;
                if (Vector3.Dot(normal, chord) < 0f) normal = -normal;
                return (normal * chord.magnitude + Vector3.up * end.y) / 3f;
            }
            return new[] { Vector3.zero, Handle(first), end - Handle(last), end };
        }

        internal SnapCurveEdge Resolve(BuildingDocument doc, PathAnchorResolver resolver, StairEdgeAnchor anchor)
        {
            if (anchor == null || doc.Find(anchor.hostId) is not BuildingNode host) return null;
            var definition = Owner.DefinitionForNode(host);
            if (!definition || !definition.edgeProvider) return null;
            return definition.edgeProvider.AttachmentEdges(doc, host, definition, resolver).FirstOrDefault(edge => edge.Key == anchor.edgeKey);
        }

        internal Vector3[] ResolvedPoints(BezierStairNode stair, BuildingDocument doc, PathAnchorResolver resolver)
        {
            if (stair.startAnchor == null && stair.endAnchor == null) return stair.points;
            var points = (Vector3[])stair.points.Clone();
            var pose = stair.transform;
            var local = Matrix4x4.TRS(pose.position, Quaternion.Euler(0, pose.yaw, 0), Vector3.one * pose.scale).inverse;
            void ResolveEnd(int end, int handle, StairEdgeAnchor anchor)
            {
                var edge = Resolve(doc, resolver, anchor);
                if (edge == null) return;
                var point = local.MultiplyPoint3x4(edge.WorldPoint(anchor.t));
                points[handle] += point - points[end];
                points[end] = point;
            }
            ResolveEnd(0, 1, stair.startAnchor);
            ResolveEnd(3, 2, stair.endAnchor);
            return points;
        }

        public override void ValidateConfiguration()
        {
            if (!(Owner.FindDefinition(DefinitionId) is BezierStairDefinition definition) ||
                !(definition.editorUIPrefab is BezierStairEditorUI) || !definition.treadMaterial)
                throw new InvalidOperationException("曲线楼梯缺少编辑面板或踏步材质。");
        }

        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var stair = new BezierStairNode
            {
                id = Guid.NewGuid().ToString("N"), parentId = parentId,
                name = Owner.FindDefinition(definitionId).displayName
            };
            stair.transform.position = position;
            session.Execute("添加曲线楼梯", document =>
            {
                if (document.Find(parentId) is HouseFloorNode floor)
                    stair.points = IndoorPoints(document, floor, position);
                if (committing)
                {
                    stair.points = OutdoorPoints(finish - start, startAnchor, endAnchor);
                    stair.startAnchor = startAnchor;
                    stair.endAnchor = endAnchor;
                }
                document.nodes.Add(stair);
            });
            return stair.id;
        }

        public override void CreateView(BuildingNode node, GameObject root) => root.AddComponent<BezierStairView>();

        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors)
        {
            var definition = (BezierStairDefinition)Owner.FindDefinition(DefinitionId);
            root.GetComponent<BezierStairView>().Present((BezierStairNode)node, definition.treadMaterial,
                ResolvedPoints((BezierStairNode)node, document, anchors), document.Find(node.parentId) is HouseFloorNode);
        }
    }
}

