using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // The book and the shutter ask the same question. A null camera checks preparation only.
    public static class PostcardConditions
    {
        public static PostcardResult Inspect(PostcardSubject subject, IslandController island, Camera camera)
        {
            var editor = island ? island.world.buildingEditor : null;
            bool ready = false, framed = false, overwater = false;
            if (editor && editor.Session != null && !editor.IsEditing)
            {
                switch (subject)
                {
                    case PostcardSubject.Cottage:
                        var paths = ShorePaths(editor, island.world.EnvironmentTransform);
                        foreach (var house in editor.Session.Document.nodes.OfType<HouseNode>())
                        {
                            if (!Live(editor, house, out var root) || LandHeight(root.transform.position, island.world.EnvironmentTransform, out var ground) && ground.point.y >= WalkWater.MeanSeaLevel) continue;
                            overwater = true;
                            var entrances = root.GetComponentsInChildren<IslandAnchorSocket>();
                            foreach (var path in paths)
                            {
                                if (!TouchesEntrance(editor, path, entrances)) continue;
                                ready = true;
                                if (camera && Visible(camera, root.transform.position + Vector3.up * 2, root.transform) &&
                                    PathInFrame(camera, editor, path)) framed = true;
                            }
                        }
                        break;
                    case PostcardSubject.Parasol:
                        foreach (var item in editor.Session.Document.nodes.OfType<ItemNode>())
                        {
                            if (item.itemId != "sun-umbrella" || !Live(editor, item, out var root)) continue;
                            var pos = root.transform.position;
                            if (!LandHeight(pos, island.world.EnvironmentTransform, out var sand) ||
                                !sand.collider.name.StartsWith("Beach", System.StringComparison.OrdinalIgnoreCase) ||
                                sand.point.y < WalkWater.MeanSeaLevel - .12f || Mathf.Abs(sand.point.y - pos.y) > .45f) continue;
                            ready = true;
                            var clock = island.DayNight;
                            if (camera && clock?.Sun && clock.Hour >= 16.5f && clock.Hour <= 18.15f &&
                                Visible(camera, pos + Vector3.up * 1.6f, root.transform) &&
                                SunInFrame(camera, -clock.Sun.transform.forward)) framed = true;
                        }
                        break;
                    case PostcardSubject.Window:
                        foreach (var window in editor.Session.Document.nodes.OfType<ItemNode>())
                        {
                            if (window.itemId != "villa-window" || !Live(editor, window, out var root) ||
                                !HouseWallPlacement.TryFindWall(editor, window, root.transform, out var wall)) continue;
                            var block = wall.GetComponentInParent<HouseBlockView>();
                            var aperture = root.GetComponentInChildren<RuntimeNegativeSpace>();
                            if (!block || !aperture || !aperture.volume) continue;
                            ready = true;
                            if (camera && IslandWalkPlayer.Active && InsideRoom(camera.transform.position, block) &&
                                SeaThroughWindow(camera, aperture.volume, root.transform)) framed = true;
                        }
                        break;
                }
            }
            return subject switch
            {
                PostcardSubject.Cottage => new PostcardResult(ready, "岸边的栈道通到入口", framed, "小屋和栈道同框", (overwater ? "✓  " : "○  ") + "在海面建起一间小屋"),
                PostcardSubject.Parasol => new PostcardResult(ready, "沙滩上立着一把遮阳伞", framed, "让伞和落日同时入镜"),
                _ => new PostcardResult(ready, "小屋的墙上装好了窗户", framed, "站在房间里，透过窗户拍到海面")
            };
        }

        static bool Live(IslandBuildingEditor editor, BuildingNode node, out GameObject root) =>
            editor.TryGetNodeObject(node.id, out root) && root.activeInHierarchy;

        static bool LandHeight(Vector3 point, Transform environment, out RaycastHit ground)
        {
            ground = default;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * 80, Vector3.down, 200, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(environment) || hit.normal.y < .45f || hit.distance >= best) continue;
                best = hit.distance;
                ground = hit;
            }
            return best < float.PositiveInfinity;
        }

        static bool Shore(Vector3 point, Transform environment) =>
            LandHeight(point, environment, out var hit) && hit.point.y >= WalkWater.MeanSeaLevel - .12f &&
            Mathf.Abs(point.y - hit.point.y) < .65f;

        static List<BoardwalkNode> ShorePaths(IslandBuildingEditor editor, Transform environment)
        {
            var paths = editor.Session.Document.nodes.OfType<BoardwalkNode>().Where(p => Live(editor, p, out _)).ToList();
            paths.RemoveAll(path => !Walkable(editor.Anchors.LocalPoints(path)));
            var available = new HashSet<string>(paths.Select(path=>path.id));
            var found = new HashSet<string>();
            foreach (var path in paths)
            {
                var points = editor.Anchors.LocalPoints(path);
                if (points.Any(p => Shore(Deck(path, p), environment))) found.Add(path.id);
            }
            // An edge snap can join either end of a chain to a point on another boardwalk.
            bool changed;
            do
            {
                changed = false;
                foreach (var path in paths)
                    foreach (var point in path.points)
                    {
                        var target = point.target;
                        if (target == null || !available.Contains(target.targetId) || target.offset.magnitude>.65f) continue;
                        if (found.Contains(target.targetId)) changed |= found.Add(path.id);
                        if (found.Contains(path.id)) changed |= found.Add(target.targetId);
                    }
            } while (changed);
            return paths.Where(p => found.Contains(p.id)).ToList();
        }

        static bool Walkable(IReadOnlyList<Vector3> points)
        {
            int samples=(points.Count-1)*6;
            var last=points[0];
            for(int i=1;i<=samples;i++)
            {
                var next=PathAnchorResolver.EvaluatePoints(points,i/(float)samples);
                var delta=next-last;
                if(Mathf.Abs(delta.y)>new Vector2(delta.x,delta.z).magnitude) return false;
                last=next;
            }
            return true;
        }

        static Vector3 Deck(BoardwalkNode path, Vector3 local) => path.transform.position +
            Quaternion.Euler(0, path.transform.yaw, 0) * ((local + Vector3.up * BoardwalkViewCurrent.DeckHeight) * path.transform.scale);

        static bool TouchesEntrance(IslandBuildingEditor editor, BoardwalkNode path, IslandAnchorSocket[] sockets)
        {
            var points = editor.Anchors.LocalPoints(path);
            foreach (var socket in sockets)
            {
                if (socket.anchorId != "entrance") continue;
                foreach (var end in new[] { points[0], points[points.Count-1] })
                {
                    var offset = Deck(path, end) - socket.transform.position;
                    if (Mathf.Abs(offset.y) < .55f && new Vector2(offset.x, offset.z).magnitude <= path.width * path.transform.scale * .5f + .35f) return true;
                }
            }
            return false;
        }

        static bool PathInFrame(Camera camera, IslandBuildingEditor editor, BoardwalkNode path)
        {
            if (!editor.TryGetNodeObject(path.id, out var root)) return false;
            var points = editor.Anchors.LocalPoints(path);
            for (int i = 0; i <= 8; i++)
                if (Visible(camera, Deck(path, PathAnchorResolver.EvaluatePoints(points, i / 8f)) + Vector3.up * .1f, root.transform)) return true;
            return false;
        }

        static bool InFrame(Camera camera, Vector3 point)
        {
            var v = camera.WorldToViewportPoint(point);
            return v.z > camera.nearClipPlane && v.x > .015f && v.x < .985f && v.y > .015f && v.y < .985f;
        }

        static bool Visible(Camera camera, Vector3 point, Transform subject)
        {
            if (!InFrame(camera, point)) return false;
            return ClearSight(camera.transform.position, point, subject);
        }

        static bool ClearSight(Vector3 from, Vector3 to, Transform allowed)
        {
            var direction = to - from;
            foreach (var hit in Physics.RaycastAll(from, direction.normalized, direction.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if ((!allowed || !hit.transform.IsChildOf(allowed)) && !hit.collider.GetComponentInParent<IslandWalkPlayer>()) return false;
            return true;
        }

        static bool SunInFrame(Camera camera, Vector3 dir)
        {
            var point = camera.transform.position + dir * 500f;
            return InFrame(camera, point) && ClearSight(camera.transform.position, point, null);
        }

        static bool InsideRoom(Vector3 point, HouseBlockView block)
        {
            var p = block.transform.InverseTransformPoint(point);
            return Mathf.Abs(p.x) < block.width * .5f && Mathf.Abs(p.z) < block.depth * .5f &&
                p.y > block.wallBase && p.y < block.wallBase + block.wallHeight;
        }

        static bool SeaThroughWindow(Camera camera, BoxCollider aperture, Transform window)
        {
            var origin = camera.transform.position;
            var plane = new Plane(Vector3.up, Vector3.up * WalkWater.MeanSeaLevel);
            for (int x = -1; x <= 1; x++)
                for (int y = -2; y <= 1; y++)
                {
                    var point = aperture.transform.TransformPoint(aperture.center +
                        Vector3.Scale(aperture.size, new Vector3(x * .3f, y * .19f, 0)));
                    if (!InFrame(camera, point)) continue;
                    var ray = new Ray(origin, (point - origin).normalized);
                    if (plane.Raycast(ray, out float distance) && distance > Vector3.Distance(origin, point) &&
                        distance < camera.farClipPlane && ClearSight(origin, ray.GetPoint(distance) - ray.direction * .04f, window)) return true;
                }
            return false;
        }
    }
}
