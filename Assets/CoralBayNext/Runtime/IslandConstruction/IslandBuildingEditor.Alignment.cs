using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        [SerializeField] Toggle autoAlignment;
        const float AlignmentPixels = 3f;
        const float MaximumCorrection = .075f;
        readonly List<(Vector3 start, Vector3 end)> alignmentGuides = new List<(Vector3, Vector3)>(2);
        internal bool HasAlignmentMatch => alignmentGuides.Count>0;
        float guideExpires;
        bool snapDragReady;
        Bounds dragFootprint;
        readonly List<Bounds> dragSnapTargets = new();

        public bool AutoAlignmentEnabled => autoAlignment && autoAlignment.isOn;

        public Vector3 AlignOnGround(Vector3 position, string movingId, bool useFootprint,
            IEnumerable<Vector3> otherPoints = null, Vector3 direction = default)
        {
            alignmentGuides.Clear();
            if (!AutoAlignmentEnabled || !sceneCamera || Session == null) return position;

            var document = Session.Document;
            var moving = document.Find(movingId);
            if (IsWallMounted(moving)) return position;
            var movingBounds = new Bounds(position, Vector3.zero);
            bool cache = dragging && movingId == dragId;
            if (cache && snapDragReady)
            {
                movingBounds = dragFootprint;
                movingBounds.center += position;
            }
            else if (useFootprint && objects.TryGetValue(movingId, out var movingRoot) && TryFootprint(movingRoot, out var footprint))
            {
                movingBounds = footprint;
                movingBounds.center += position - movingRoot.transform.position;
            }

            direction.y = 0f;
            direction.Normalize();
            bool constrained = direction.sqrMagnitude > .001f;
            bool allowX = !constrained || Mathf.Abs(direction.x) >= Mathf.Abs(direction.z);
            bool allowZ = !constrained || !allowX;
            float bestX = AlignmentPixels, bestZ = AlignmentPixels;
            float offsetX = 0, offsetZ = 0;
            Vector3 xSource = default, zSource = default, xTarget = default, zTarget = default;
            float reach = 3f + Mathf.Max(movingBounds.extents.x, movingBounds.extents.z);

            void Consider(Bounds target)
            {
                var nearest = target.ClosestPoint(movingBounds.center) - movingBounds.center;
                if (Mathf.Abs(nearest.x) > reach || Mathf.Abs(nearest.z) > reach) return;
                if (Mathf.Abs(nearest.y) > 1f) return;

                for (int i = 0; i < 3; i++)
                {
                    var source = Feature(movingBounds, i);
                    for (int j = 0; j < 3; j++)
                    {
                        if (movingBounds.size != Vector3.zero && target.size != Vector3.zero && (i == 1) != (j == 1)) continue;
                        var feature = Feature(target, j);
                        float x = feature.x - source.x;
                        float z = feature.z - source.z;
                        if (allowX && SnapDistance(source, constrained ? direction * (x / direction.x) : Vector3.right * x, ref bestX))
                        { offsetX = x; xSource = source; xTarget = feature; }
                        if (allowZ && SnapDistance(source, constrained ? direction * (z / direction.z) : Vector3.forward * z, ref bestZ))
                        { offsetZ = z; zSource = source; zTarget = feature; }
                    }
                }
            }

            if (otherPoints != null)
                foreach (var point in otherPoints) Consider(new Bounds(point, Vector3.zero));

            if (cache && snapDragReady)
            {
                foreach (var target in dragSnapTargets) Consider(target);
            }
            else
            {
                if (cache) dragSnapTargets.Clear();
                foreach (var node in document.nodes)
                {
                    if (!(node is SpatialNode spatial) || node.id == movingId ||
                        document.IsInside(node.id, movingId) || document.IsInside(movingId, node.id)) continue;
                    if (moving is HouseBlockNode block && (!(node is HouseBlockNode other) ||
                        other.parentId != block.parentId || other.floorIndex != block.floorIndex)) continue;
                    if (moving is HouseNode && !(node is HouseNode)) continue;
                    if (!(moving is HouseBlockNode) && !(moving is HouseNode) && node.parentId != moving?.parentId) continue;
                    var delta = spatial.transform.position - position;
                    if (!cache && (Mathf.Abs(delta.x) > reach + 25f || Mathf.Abs(delta.z) > reach + 25f)) continue;
                    if (objects.TryGetValue(node.id, out var root) && TryFootprint(root, out var bounds))
                    {
                        if (cache) dragSnapTargets.Add(bounds);
                        Consider(bounds);
                    }
                }
                if (cache)
                {
                    dragFootprint = movingBounds;
                    dragFootprint.center -= position;
                    snapDragReady = true;
                }
            }

            var correction = constrained ? direction * (allowX ? offsetX / direction.x : offsetZ / direction.z) : new Vector3(offsetX, 0f, offsetZ);
            if (bestX < AlignmentPixels) AddGuide(xSource + correction, xTarget, Vector3.forward);
            if (bestZ < AlignmentPixels) AddGuide(zSource + correction, zTarget, Vector3.right);
            guideExpires = Time.unscaledTime + .12f;
            return position + correction;
        }

        static Vector3 Feature(Bounds bounds, int index)
        {
            var point = index == 0 ? bounds.min : index == 1 ? bounds.center : bounds.max;
            point.y = bounds.center.y;
            return point;
        }

        bool SnapDistance(Vector3 source, Vector3 correction, ref float best)
        {
            if (correction.sqrMagnitude > MaximumCorrection * MaximumCorrection) return false;
            var start = sceneCamera.WorldToScreenPoint(source);
            var end = sceneCamera.WorldToScreenPoint(source + correction);
            if (start.z <= 0 || end.z <= 0) return false;
            float pixels = Vector2.Distance(start, end);
            if (pixels >= best) return false;
            best = pixels;
            return true;
        }

        bool TryFootprint(GameObject root, out Bounds bounds)
        {
            bounds = default;
            if (!root || !root.activeInHierarchy) return false;
            var block = root.GetComponentInChildren<HouseBlockView>();
            if (block && root.GetComponent<NodeView>() == block.GetComponentInParent<NodeView>())
            {
                var transform = block.transform;
                var center = Vector3.up * (block.wallBase + block.wallHeight * .5f);
                bounds = new Bounds(transform.TransformPoint(center), Vector3.zero);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        bounds.Encapsulate(transform.TransformPoint(center +
                            new Vector3(x * block.width * .5f, 0, z * block.depth * .5f)));
                return true;
            }
            bool found = false;
            foreach (var collider in root.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled || collider.isTrigger) continue;
                if (found) bounds.Encapsulate(collider.bounds);
                else { bounds = collider.bounds; found = true; }
            }
            return found;
        }

        void AddGuide(Vector3 source, Vector3 target, Vector3 axis)
        {
            target.y = source.y;
            if (Mathf.Abs(Vector3.Dot(target - source, axis)) < .3f)
            {
                target = source + axis * .8f;
                source -= axis * .8f;
            }
            alignmentGuides.Add((source, target));
        }

        void OnGUI()
        {
            DrawPassageLandings();
            DrawPlatformAir();
            DrawWaterLevel();
            DrawItemShape();
            DrawChairHandles();
            if(Event.current.type==EventType.Repaint && sceneCamera && TryGetHouseCenter(out var houseCenter))
            {
                CurveScreenHandles.Draw(sceneCamera,houseCenter,new Color(1f,.75f,.2f),10f);
                objectHeight.Draw(sceneCamera,houseCenter,dragging && raisingObject);
            }
            if(editing && !placing && sceneCamera && groupHandle && Event.current.type==EventType.Repaint)
                objectHeight.Draw(sceneCamera,groupHandle.transform.position+Vector3.up*.2f,dragging && raisingObject);
            DrawHammockHandles();
            if (!editing || !AutoAlignmentEnabled || !sceneCamera || Time.unscaledTime > guideExpires ||
                Event.current.type != EventType.Repaint) return;
            var color = GUI.color;
            var matrix = GUI.matrix;
            GUI.color = new Color(1f, .48f, .8f);
            foreach (var guide in alignmentGuides)
            {
                var a = sceneCamera.WorldToScreenPoint(guide.start);
                var b = sceneCamera.WorldToScreenPoint(guide.end);
                if (a.z <= 0 || b.z <= 0) continue;
                var start = new Vector2(a.x, Screen.height - a.y);
                var delta = new Vector2(b.x - a.x, a.y - b.y);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
                GUI.DrawTexture(new Rect(start.x, start.y, delta.magnitude, 2f), Texture2D.whiteTexture);
                GUI.matrix = matrix;
            }
            GUI.color = color;
        }
    }
}

