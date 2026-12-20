using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class SunrisePhotoChecker : PhotoTaskChecker
    {
        public Text siteLabel, framingLabel;
        [SerializeField] BuildingItemDefinition viewpointItem;
        IslandItemPlacement? captured;
        public override IslandItemPlacement? CapturedItem => captured;
        readonly HashSet<Renderer> excluded = new();
        readonly Plane[] planes = new Plane[6];
        int revision = -1;
        Transform scannedRoot;

        void CollectSubjects(Transform root, int currentRevision)
        {
            if (root == scannedRoot && revision == currentRevision) return;
            scannedRoot = root;
            revision = currentRevision;
            excluded.Clear();
            void Add(Transform subject)
            {
                foreach (var r in subject.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) excluded.Add(r);
            }
            foreach (var node in root.GetComponentsInChildren<NodeView>())
                if (node.Definition && (node.Definition is HouseDefinition || node.Definition.HasTag("tree") ||
                    node.Definition.itemType == "palm-tree")) Add(node.transform);
            foreach (var mark in root.GetComponentsInChildren<PhotoSubject>())
                if (mark.kind == PhotoSubject.Kind.Tree || mark.kind == PhotoSubject.Kind.House) Add(mark.transform);
            foreach (var house in root.GetComponentsInChildren<WalkLandmark>())
                if (house.HasTag(WalkLandmark.Residence)) Add(house.transform);
        }

        // Restrict the probes to each candidate's projected bounds so even a distant treetop
        // or a roof entering at the edge gets checked independently of the beach samples.
        bool InShot(Camera camera, Renderer renderer)
        {
            var bounds = renderer.bounds;
            if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return false;
            Vector2 min = Vector2.one, max = Vector2.zero;
            for (int i = 0; i < 8; i++)
            {
                var p = camera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (p.z <= camera.nearClipPlane) { min = Vector2.zero; max = Vector2.one; break; }
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            min = Vector2.Max(min, Vector2.zero);
            max = Vector2.Min(max, Vector2.one);
            if (min.x >= max.x || min.y >= max.y) return false;
            var collider = renderer.GetComponent<Collider>();
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
            {
                var ray = camera.ViewportPointToRay(new Vector3(Mathf.Lerp(min.x,max.x,(x+.5f)/7),
                    Mathf.Lerp(min.y,max.y,(y+.5f)/7)));
                float distance;
                if (collider && collider.enabled)
                {
                    if (!collider.Raycast(ray, out var hit, camera.farClipPlane)) continue;
                    distance = hit.distance;
                }
                else if (!bounds.IntersectRay(ray, out distance)) continue;
                if (!Blocked(ray, distance - .025f)) return true;
            }
            return false;
        }

        static bool Blocked(Ray ray, float distance)
        {
            if (distance <= 0) return false;
            foreach (var hit in Physics.RaycastAll(ray, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
                if (PhotoSight.Blocks(hit.collider)) return true;
            return false;
        }

        static bool BeachInShot(Camera camera, float sea, out Vector3 beach)
        {
            beach = default;
            // Start at the lower centre, where the beach is normally framed.
            for (int y = 0; y < 16; y++)
            for (int i = 0; i < 25; i++)
            {
                int x = 12 + (i % 2 == 0 ? -i / 2 : (i + 1) / 2);
                var ray = camera.ViewportPointToRay(new Vector3((x+.5f)/25, (y+.5f)/16));
                if (!Physics.Raycast(ray, out var h, camera.farClipPlane, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    h.point.y < sea || h.normal.y < .45f || h.collider.GetComponentInParent<ISurfaceTagSource>()?.HasTag("beach") != true) continue;
                beach = h.point;
                return true;
            }
            return false;
        }

        public override bool Evaluate(Camera camera)
        {
            var island = IslandController.Instance;
            return EvaluateView(camera, island ? island.world : null, island ? island.DayNight : null);
        }

        internal bool EvaluateView(Camera camera, ArrivalIslandWorld world, IIslandDayNightController clock)
        {
            captured = null;
            if (!camera || !world || !world.worldRoot) return false;
            var root = world.worldRoot.transform;
            float sea = world.SeaSurface?.MeanSeaLevel ?? 0f;
            var sun = clock?.Sun;
            bool sunrise = sun && SunriseWatchSpot.IsViewingHour(clock.Hour) && -sun.transform.forward.y >= 0 &&
                PostcardConditions.SunInFrame(camera, -sun.transform.forward);
            bool sand = BeachInShot(camera, sea, out var beach);
            CollectSubjects(root, world.buildingEditor ? world.buildingEditor.Session?.Revision ?? -1 : -1);
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            bool clear = true;
            foreach (var r in excluded)
                if (r && r.enabled && r.gameObject.activeInHierarchy && (camera.cullingMask & (1 << r.gameObject.layer)) != 0 && InShot(camera,r))
                { clear = false; break; }
            siteLabel.text = (sand ? "✓ " : "○ ") + GameText.Get("SunrisePhotoChecker.EvaluateView") + (clear ? "✓ " : "○ ") + GameText.Get("SunrisePhotoChecker.EvaluateView.2");
            framingLabel.text = (sunrise ? "✓ " : "○ ") + GameText.Get("SunrisePhotoChecker.EvaluateView.3");
            if (!sand || !clear || !sunrise) return false;
            var walker = IslandWalkPlayer.Active;
            var feet = walker ? walker.transform.position : camera.transform.position;
            // Keep the photographer's standing point. From water or midair, use the visible beach.
            if (Physics.Raycast(feet + Vector3.up*.4f, Vector3.down, out var ground, 1.2f,
                Physics.DefaultRaycastLayers & ~(1 << 2), QueryTriggerInteraction.Ignore) &&
                ground.normal.y > .6f && ground.point.y >= sea && !(walker && walker.IsSwimming))
                beach = ground.point;
            Vector3 heading = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (heading.sqrMagnitude < .001f) heading = Vector3.ProjectOnPlane(-sun.transform.forward, Vector3.up);
            if (!viewpointItem) throw new System.InvalidOperationException("Missing viewpoint item definition.");
            captured = new IslandItemPlacement { definition = viewpointItem, position = beach,
                yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg };
            return true;
        }
    }
}
