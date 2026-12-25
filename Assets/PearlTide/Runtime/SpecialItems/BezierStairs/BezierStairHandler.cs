using System;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public class BezierStairHandler : CurvePathBuildingHandler, IWalkPointPlacementTool
    {
        public override string NodeKind => PearlTide.Model.Buildings.BezierStairNode.DefinitionId;
        public override string DefinitionId => BezierStairNode.DefinitionId;
        public override bool SupportsDefinition(string id) => Owner.FindDefinition(id) is BezierStairDefinition and not WaterSlideDefinition;
        public override bool Supports(BuildingNode node) => node is BezierStairNode && node is not SlideNode;
        protected BezierStairPathTool pathTool;
        internal override CurvePathTool Tool => pathTool;
        internal override CurvePathTool BindTool(CurvePathEditorUI view)
        {
            if (!pathTool) pathTool = gameObject.AddComponent<BezierStairPathTool>();
            pathTool.stairHandler = this;
            return pathTool;
        }

        public override bool RequiresPlacementDocument => committing && (startAnchor != null || endAnchor != null);
        bool hasStart, committing;
        Vector3 start, finish;
        StairEdgeAnchor startAnchor, endAnchor;
        string startParent;
        Mesh previewCube;

        public override bool PreparePlacement(string definitionId, BuildingNode selected, ref string parentId)
        {
            if (SupportsDefinition(definitionId)){hasStart=false;startAnchor=null;endAnchor=null;}
            return true;
        }

        bool Locate(BezierStairDefinition definition, Vector2 pointer, bool highlight, out Vector3 point,
            out string parent, out StairEdgeAnchor anchor)
        {
            anchor = null;
            parent = Owner.PlacementParent;
            bool surface = Owner.TryPlacementPose(definition, pointer, ref parent, out point, out _, out _, out _);
            if (definition is not WaterSlideDefinition && !hasStart && surface && Owner.Session.Document.Find(parent) is HouseFloorNode {index: >=0}) return true;
            if (Owner.TryPickCurveEdge(pointer, null, 16f * 16f, out var host, out var edge, out var range, out float t, attachment: true))
            {
                if (highlight) Owner.HighlightRailingEdge(edge, range);
                float offset=definition is WaterSlideDefinition ? -.27f : 0f;
                point = edge.WorldPoint(t)+Vector3.up*offset;
                anchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = t,heightOffset=offset };
                if(Owner.Session.Document.Find(Owner.PlacementParent) is HouseNode selectedHouse)
                    parent=Owner.FloorForSupport(selectedHouse,host)?.id ?? parent;
                return true;
            }
            if (!surface && hasStart)
            {
                var ray = Owner.sceneCamera.ScreenPointToRay(pointer);
                if (!new Plane(Vector3.up, start).Raycast(ray, out float distance)) return false;
                point = Owner.PathEndpoint(ray.GetPoint(distance));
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
            bool inside = definition is not WaterSlideDefinition && !hasStart && Owner.Session.Document.Find(parent) is HouseFloorNode {index: >=0};
            if (!hasStart && !inside)
            {
                Draw(point, Quaternion.identity, new Vector3(.25f, .06f, .25f));
                return;
            }
            var origin = inside ? point : start;
            var points = inside ? IndoorPoints(Owner.Session.Document, (HouseFloorNode)Owner.Session.Document.Find(parent), point)
                : OutdoorPoints(point - start, startAnchor, hoverAnchor);
            points=definition.InitialControls(points, inside);
            var orientation = inside ? Quaternion.Euler(0,Owner.CatalogYaw(parent),0) : Quaternion.identity;
            BezierStairView.ForEachTread(points, 1f, (a, b, run, last) =>
                Draw(origin + orientation * BezierStairView.Center(a, b), orientation * Quaternion.LookRotation(run),
                    new Vector3(1.5f, .2f, run.magnitude + .06f)));
        }

        internal void Pick(BezierStairDefinition definition, Vector2 pointer, bool repeat)
        {
            if (!Locate(definition, pointer, false, out var point, out var parent, out var anchor)) return;
            if (!hasStart)
            {
                if (definition is not WaterSlideDefinition && Owner.Session.Document.Find(parent) is HouseFloorNode {index: >=0})
                {
                    Owner.FinishPointerPlacement(parent, point, Owner.CatalogYaw(parent), repeat);
                    return;
                }
                start = point;
                startParent = parent;
                startAnchor = anchor;
                hasStart = true;
                Owner.status.text = GameText.Get("BezierStairHandler.Pick");
                return;
            }
            if (Vector3.ProjectOnPlane(point - start, Vector3.up).sqrMagnitude < .04f)
            {
                Owner.status.text = GameText.Get("BezierStairHandler.Pick.2");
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
            var points = BezierStairNode.DefaultControls();
            if (document.Find(floor.parentId) is not HouseNode house) return points;
            float? landing = HouseBlockDefinition.LevelGround(document, house, floor.index + 1) +
                BuildingGeometry.FloorCeilingSolver.FloorTopOffset * house.transform.scale;
            if (!landing.HasValue)
            {
                foreach (var block in document.Children(house.id).OfType<HouseBlockNode>())
                {
                    if (block.floorIndex != floor.index || !Owner.TryGetNodeObject(block.id, out var root)) continue;
                    var room = root.GetComponentInChildren<HouseBlockView>(true);
                    if (!room) continue;
                    var local = room.transform.InverseTransformPoint(position);
                    if (Mathf.Abs(local.x) > room.width * .5f || Mathf.Abs(local.z) > room.depth * .5f) continue;
                    float top = room.transform.TransformPoint(Vector3.up * (room.wallBase + room.InteriorHeight)).y;
                    if (!landing.HasValue || top < landing.Value) landing = top;
                }
            }
            if (landing is float height && height > position.y)
                for (int i = 1; i < points.Length; i++) points[i].y *= (height - position.y) / 3f;
            return points;
        }

        string walkParent;
        StairEdgeAnchor walkStartAnchor;

        string IWalkPointPlacementTool.PickWalkPoint(BuildingDefinition definition, Ray ray, Transform actor,
            ref Transform first, ref Vector3 local)
        {
            string parent = "";
            if (!Owner.TryPlacementPose(definition, ray, ref parent, out var point, out _, out var reason, out _, actor))
                return reason ?? GameText.Get("BezierStairHandler.PickWalkPoint");
            if (Vector3.Distance(ray.origin, point) > 12f) return GameText.Get("BezierStairHandler.PickWalkPoint.2");
            if (definition is not WaterSlideDefinition && !first && Owner.Session.Document.Find(parent) is HouseFloorNode {index: >=0})
                return Owner.FinishWalkPlacement(definition, parent, point, Owner.Session.Document.PlacementHeading(parent) ?? 0f) ?? GameText.Get("BezierStairHandler.PickWalkPoint.3");

            var camera = actor.GetComponentInChildren<Camera>();
            StairEdgeAnchor anchor = null;
            if (camera && Owner.TryPickCurveEdge(camera.WorldToScreenPoint(point), null, 256f, out var host,
                out var edge, out _, out var t, camera, attachment: true) && Vector3.Distance(edge.WorldPoint(t), point) < 1f)
            {
                float offset=definition is WaterSlideDefinition ? -.27f : 0f;
                point = edge.WorldPoint(t)+Vector3.up*offset;
                anchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = t,heightOffset=offset };
            }
            if (!first)
            {
                first = Owner.transform;
                local = first.InverseTransformPoint(point);
                walkParent = parent;
                walkStartAnchor = anchor;
                return GameText.Get("BezierStairHandler.PickWalkPoint.4");
            }
            start = first.TransformPoint(local);
            var attached = Resolve(Owner.Session.Document, Owner.Anchors, walkStartAnchor);
            if (attached != null) start = attached.WorldPoint(walkStartAnchor.t)+Vector3.up*walkStartAnchor.heightOffset;
            if (Vector3.ProjectOnPlane(point - start, Vector3.up).sqrMagnitude < .04f) return GameText.Get("BezierStairHandler.Pick.2");
            finish = point;
            startAnchor = walkStartAnchor;
            endAnchor = anchor;
            committing = true;
            try
            {
                string error = Owner.FinishWalkPlacement(definition, walkParent, start);
                if (error != null) return error;
                first = null;
                return GameText.Get("BezierStairHandler.PickWalkPoint.3");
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

        internal SnapCurveEdge Resolve(BuildingDocument doc,PathAnchorResolver resolver,StairEdgeAnchor anchor) =>
            resolver.ResolveStairAnchor(anchor);

        internal Vector3[] ResolvedPoints(BezierStairNode stair,BuildingDocument doc,PathAnchorResolver resolver) =>
            resolver.StairControls(stair);

        public override void ValidateConfiguration()
        {
            if (!(Owner.FindDefinition(DefinitionId) is BezierStairDefinition definition) ||
                !(definition.editorUIPrefab is CurvePathEditorUI) || !definition.treadMaterial)
                throw new InvalidOperationException("曲线楼梯缺少编辑面板或踏步材质。");
        }

        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var stair = NewPathNode(definitionId);
            stair.id=Guid.NewGuid().ToString("N");
            stair.parentId=parentId;
            stair.transform.position = position;
            session.Execute(GameText.Get("BezierStairHandler.Create"), document =>
            {
                var floor = stair is SlideNode ? null : document.Find(parentId) as HouseFloorNode;
                bool indoors = floor is { index: >= 0 } && !committing;
                if (indoors)
                    stair.path.SetControlPoints(IndoorPoints(document, floor, position));
                if (committing)
                {
                    stair.path.SetControlPoints(OutdoorPoints(finish - start, startAnchor, endAnchor));
                    stair.startAnchor = startAnchor;
                    stair.endAnchor = endAnchor;
                }
                if(Owner.FindDefinition(definitionId) is BezierStairDefinition preset && preset.initialShape!=BezierStairDefinition.StairShape.Curve)
                {
                    stair.path.SetControlPoints(preset.InitialControls(stair.path.GetControlPoints(), indoors));
                    if(preset.initialShape==BezierStairDefinition.StairShape.Corner)
                        stair.path.Points[1].rightAngleTurn=1;
                }
                document.nodes.Add(stair);
                AddCompanions(document,stair,definitionId);
            });
            return stair.id;
        }

        protected virtual BezierStairNode NewPathNode(string definitionId)=>new BezierStairNode();
        protected virtual void AddCompanions(BuildingDocument document,BezierStairNode node,string definitionId){}
        public override void CreateView(BuildingNode node, GameObject root) => root.AddComponent<BezierStairView>();

        internal virtual void PreviewGeometry(BezierStairNode stair,GameObject root,Vector3[] controls,float width,RibbonBezierPath path)
        {
            var definition = (BezierStairDefinition)Owner.FindDefinition(DefinitionId);
            root.GetComponent<BezierStairView>().Present(width,definition.treadMaterial,controls,
                Owner.Session.Document.Find(stair.parentId) is HouseFloorNode {index: >=0},path,
                (Owner.Session.Document.Find(stair.parentId) as HouseFloorNode)?.index ?? -1);
        }

        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors)
        {
            var definition = (BezierStairDefinition)Owner.FindDefinition(DefinitionId);
            var stair = (BezierStairNode)node;
            root.GetComponent<BezierStairView>().Present(stair.width, definition.treadMaterial,
                ResolvedPoints(stair, document, anchors), document.Find(node.parentId) is HouseFloorNode {index: >=0},stair.path,
                (document.Find(node.parentId) as HouseFloorNode)?.index ?? -1);
        }
    }
}

