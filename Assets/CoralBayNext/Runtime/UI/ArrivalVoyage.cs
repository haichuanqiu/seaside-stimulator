using CoralBayNext.Model.Buildings;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    // The voyage owns the vessel until handoff to the loaded island.
    [DefaultExecutionOrder(500)]
    public sealed class ArrivalVoyage : MonoBehaviour
    {
        [SerializeField] YachtDefinition yacht;
        [SerializeField] Text destination, stage, percent;
        [SerializeField] Image progress, curtain;
        [SerializeField] CanvasGroup captions;

        Camera eye;
        IslandOrbitCamera orbit;
        bool restoreOrbit;
        Vector3 savedPosition, start;
        Quaternion savedRotation, course;
        float savedFov, savedNear, elapsed, target, shown, approach;
        // Keep the player and the camera on the same starboard walkway.
        internal static readonly Vector3 DeckSpawn = new(2.55f, 1.17f, -3.8f);
        internal const float DeckYaw = 24f;
        Transform ship, islandRoot;
        readonly System.Collections.Generic.List<Collider> deckColliders = new();
        IIslandSeaSurface sea;
        Vector3 end, deckEye, lastEye;
        Quaternion lastLook;
        float duration, blend;
        bool moored, handingOver;
        int displayed = -1;

        GameObject menuWater;
        // Look forward over the starboard rail while the island loads to port.
        const float OffshoreYaw = 58f;
        Transform boarded;
        Vector3 localEye;
        Quaternion localLook;
        public Quaternion DeckLook => lastLook;
        float waveLag;
        int firstSeaFrame;

        public void Warm(ArrivalIslandDefinition origin, IIslandSeaSurface current)
        {
            ship = Instantiate(yacht.vesselPrefab, transform, false).transform;
            ship.name = GameText.Get("ArrivalVoyage.Warm");
            ship.GetComponent<YachtView>().enabled = false;
            foreach (var c in ship.GetComponentsInChildren<Collider>(true))
                if (c.enabled) { deckColliders.Add(c); c.enabled = false; }
            foreach (var sign in ship.GetComponentsInChildren<TextMesh>(true)) sign.gameObject.SetActive(false);
            deckEye = DeckSpawn + Vector3.up * 1.62f;

            // All islands share the lagoon material. Render its real camera passes once
            // behind the title; during island transfers the outgoing sea is still live.
            sea = current;
            if (sea != null) return;
            var source = (Component)origin.environmentPrefab.GetComponentInChildren<IIslandSeaSurface>(true);
            menuWater = Instantiate(source.gameObject, Vector3.down * 4, Quaternion.identity);
            sea = menuWater.GetComponent<IIslandSeaSurface>();
            sea.ConfigureOpenSea((IIslandSeaSurface)source);
            WarmWaterFrame();
        }

        async void WarmWaterFrame()
        {
            try
            {
                await Awaitable.EndOfFrameAsync(destroyCancellationToken);
                if (menuWater && !eye) menuWater.GetComponent<MeshRenderer>().enabled = false;
            }
            catch (System.OperationCanceledException) { }
        }

        public void Prepare(ArrivalIslandDefinition island, Camera camera)
        {
            foreach (var label in GetComponentsInChildren<Text>(true)) label.font = IslandUIFont.Display;
            destination.text = island.displayName;
            stage.text = GameText.Get("ArrivalVoyage.Prepare");
            progress.rectTransform.anchorMax = Vector2.up;
            curtain.color = Color.clear;
            ship.SetParent(null, false);
            eye = camera;
            firstSeaFrame = Time.frameCount;
            savedLock = Cursor.lockState;
            savedVisible = Cursor.visible;
            CaptureMouse();
            ReleaseWarmWater();
            course = Quaternion.identity;
            orbit = eye.GetComponent<IslandOrbitCamera>();
            restoreOrbit = orbit && orbit.enabled;
            if (orbit) orbit.enabled = false;
            savedPosition = eye.transform.position;
            savedRotation = eye.transform.rotation;
            savedFov = eye.fieldOfView;
            savedNear = eye.nearClipPlane;
            eye.fieldOfView = 68;
            eye.nearClipPlane = .06f;
        }

        void ReleaseWarmWater()
        {
            if (menuWater)
            {
                menuWater.SetActive(false);
                Destroy(menuWater);
                menuWater = null;
            }
        }

        public void EnvironmentReady(ArrivalIslandWorld world, BuildingDocument layout, BuildingWorldData buildings, EconomyManager economy)
        {
            sea = world.SeaSurface;
            eye.fieldOfView = 68;
            eye.nearClipPlane = .06f;
            // The orbit controller has now initialized the island's build camera.
            savedPosition = eye.transform.position;
            savedRotation = eye.transform.rotation;
            islandRoot = world.worldRoot.transform;
            course = Quaternion.Euler(0, world.CurrentIsland.viewYaw, 0);
            Physics.SyncTransforms();
            if (!PlanDock(world, layout, buildings, economy))
                end = FindAnchorage(world);
            end.y = sea.MeanSeaLevel;
            float length = ClearRun(world, end, course);
            start = end - course * Vector3.forward * length;
            duration = Mathf.Clamp(length / 6f, 7f, 8f);
            Pose();
        }

        bool PlanDock(ArrivalIslandWorld world, BuildingDocument layout, BuildingWorldData buildings, EconomyManager economy)
        {
            if (!layout.nodes.Any(ArrivalDockDefinition.IsDock)) return false;
            if (buildings.Find(ArrivalDockDefinition.ItemId) is not ArrivalDockDefinition asset || !asset.prefab) return false;
            var pier = asset.prefab.GetComponentInChildren<YachtMarina>(true);
            if (!pier || !pier.Berth) return false;
            string id = world.CurrentIsland.islandId;
            var complete = economy.Completed(id, layout);
            CoralBayNext.Simulation.IslandMetadata metadata;
            try { metadata = new IslandMetadataStore(IslandSaveSlot.Root, id).Read(); }
            catch (System.Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or System.UnauthorizedAccessException or System.ArgumentException)
            {
                metadata = new CoralBayNext.Simulation.IslandMetadata { islandId = id };
            }
            metadata.ReconcileDocks(layout.nodes.Where(ArrivalDockDefinition.IsDock).Select(n => n.id));
            foreach (string key in metadata.dockOrder.OrderByDescending(k => k == metadata.defaultDockId))
            {
                if (!complete.Includes(key)) continue;
                var pose = layout.World(key);
                var origin = islandRoot.TransformPoint(pose.Position);
                var rotation = islandRoot.rotation * Quaternion.Euler(0, pose.Yaw, 0);
                if (!asset.CheckSite(world, origin, rotation.eulerAngles.y, out _)) continue;
                var root = asset.prefab.transform;
                end = origin + rotation * (root.InverseTransformPoint(pier.Berth.position) * pose.Scale);
                course = rotation * Quaternion.Inverse(root.rotation) * pier.Berth.rotation;
                moored = true;
                return true;
            }
            return false;
        }

        public Transform Board(IslandController controller, EconomyManager economy)
        {
            // Validate the destination once live colliders exist. Walking starts now,
            // independently of the remaining distance and deferred house meshes.
            var world = controller.world;
            var dock = ResolveDock(controller, economy);
            course = Quaternion.Euler(0, dock ? dock.Berth.eulerAngles.y : world.CurrentIsland.viewYaw, 0);
            end = dock ? dock.Berth.position : FindAnchorage(world);
            end.y = sea.MeanSeaLevel;
            boarded = ship;
            boarded.SetParent(islandRoot, true);
            localEye = boarded.InverseTransformPoint(lastEye);
            localLook = Quaternion.Inverse(boarded.rotation) * lastLook;
            foreach (var collider in deckColliders) collider.enabled = true;
            Physics.SyncTransforms();
            var distance = Vector3.ProjectOnPlane(end - boarded.position, Vector3.up).magnitude;
            float remaining = Mathf.Max(duration - elapsed, distance / 6f);
            boarded.GetComponent<YachtView>().ContinueApproach(end, course, remaining);
            ship = null;
            shown = target = 1f;
            percent.text = "100%";
            stage.text = GameText.Get("ArrivalVoyage.Board");
            progress.rectTransform.anchorMax = Vector2.one;
            return boarded;
        }

        // Extend the checked berth corridor only while the entire hull has open water.
        static float ClearRun(ArrivalIslandWorld world, Vector3 berth, Quaternion heading)
        {
            var reef = world.EnvironmentTransform.GetComponent<IslandReefGardens>();
            float distance = 0;
            for (int step = 2; step <= 46; step += 2)
            {
                var stern = berth - heading * Vector3.forward * (step + 5.5f);
                for (int side = -3; side <= 3; side += 3)
                {
                    float depth = reef ? reef.DepthBelowSea(stern + heading * Vector3.right * side) : float.NaN;
                    if (depth < 2) return distance;
                }
                if (Physics.CheckBox(stern + Vector3.up * 2, new Vector3(3.38f, 3.9f, 1.05f),
                    heading, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                distance = step;
            }
            return distance;
        }

        public void Report(float value)
        {
            target = Mathf.Max(target, value);
        }

        CursorLockMode savedLock;
        bool savedVisible;
        int ignoreThrough;
        Vector2 look;

        void CaptureMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            ignoreThrough = Time.frameCount + 1;
        }

        // Integrate sensitivity proportional to remaining travel. Reverse at full
        // speed, without accumulating excess mouse travel against the stop.
        static float SoftTurn(float angle, float delta, float negativeLimit, float positiveLimit)
        {
            if (delta == 0) return angle;
            float sign = Mathf.Sign(delta);
            float limit = sign > 0 ? positiveLimit : negativeLimit;
            float along = angle * sign;
            float distance = Mathf.Abs(delta) + Mathf.Min(0, along);
            if (distance <= 0) return angle + delta;
            if (limit <= 0) return 0;
            return sign * (limit - (limit - Mathf.Max(0, along)) * Mathf.Exp(-distance / limit));
        }

        void ReadDeckLook()
        {
            if (!Application.isFocused || Mouse.current == null) return;
            if (Cursor.lockState != CursorLockMode.Locked) CaptureMouse();
            if (Time.frameCount <= ignoreThrough) return;
            Vector2 delta = Mouse.current.delta.ReadValue() * .12f;
            // Reserve the forward horizon on wide screens while the island loads.
            float halfView = Mathf.Atan(Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad) * eye.aspect) * Mathf.Rad2Deg;
            float port = Mathf.Clamp(OffshoreYaw - halfView - 2f, 0f, 12f);
            look.x = SoftTurn(Mathf.Max(-port, look.x), delta.x, port, 32f);
            look.y = SoftTurn(look.y, -delta.y, 14f, 18f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .08f);
            if (handingOver)
            {
                blend = Mathf.Min(1, blend + dt / .38f);
                float t = Mathf.SmoothStep(0, 1, blend);
                if (boarded)
                {
                    lastEye = boarded.TransformPoint(localEye);
                    lastLook = boarded.rotation * localLook;
                }
                // Walk mode has already updated the live, collision-adjusted camera this frame.
                eye.transform.SetPositionAndRotation(Vector3.Lerp(lastEye, eye.transform.position, t),
                    Quaternion.Slerp(lastLook, eye.transform.rotation, t));
                eye.fieldOfView = Mathf.Lerp(68, walkFov, t);
                captions.alpha = 1 - t;
                return;
            }
            if (ship)
            {
                // Carry the same clock across the ocean swap. Recover lost time
                // at up to 15% extra speed, including after a long loading frame.
                if (eye && Time.frameCount != firstSeaFrame)
                {
                    float step = Time.deltaTime;
                    waveLag = Mathf.Max(0, waveLag + step - Mathf.Min(.05f, step * 1.15f));
                    sea.SetVoyageTimeLag(waveLag);
                }
                if (eye && !released) ReadDeckLook();
                elapsed += dt;
                approach = Mathf.Clamp01(elapsed / duration);
                Pose();
            }
            shown = Mathf.MoveTowards(shown, Mathf.Min(.99f, target), dt * .85f);
            progress.rectTransform.anchorMax = new Vector2(shown, 1);
            int value = Mathf.FloorToInt(shown * 100);
            if (displayed != value)
            {
                displayed = value;
                percent.text = value + "%";
                if (ship) stage.text = approach < .65f ? GameText.Get("ArrivalVoyage.LateUpdate") : moored ? GameText.Get("ArrivalVoyage.LateUpdate.2") : GameText.Get("ArrivalVoyage.LateUpdate.3");
            }
        }

        void Pose()
        {
            float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.45f, 1, approach));
            var point = Vector3.Lerp(start, end, approach);
            var heading = course;
            point.y += sea.WaveOffset(point) * (1 - settle);
            float pitch = Mathf.Sin(elapsed * 1.65f) * .55f * (1 - settle);
            float roll = Mathf.Sin(elapsed * 1.16f) * .85f * (1 - settle);
            ship.SetPositionAndRotation(point, heading * Quaternion.Euler(pitch, 0, roll));
            // Only pan the camera when the real approach is established.
            float pan = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .98f, approach));
            // Stay at standing height on the starboard walkway throughout the shot.
            lastEye = ship.TransformPoint(deckEye + Vector3.left * (.24f * (1 - pan)));
            float weight = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.68f, 1f, approach));
            lastLook = heading * Quaternion.Euler(Mathf.Lerp(17, 10, pan) + pitch * .3f + look.y * weight,
                Mathf.Lerp(OffshoreYaw, DeckYaw, pan) + look.x * weight, roll * .25f);
            eye.transform.SetPositionAndRotation(lastEye, lastLook);
        }

        Vector3 FindAnchorage(ArrivalIslandWorld world)
        {
            var center = world.EnvironmentTransform.TransformPoint(world.CurrentIsland.viewTarget);
            center.y = sea.MeanSeaLevel;
            var reef = world.EnvironmentTransform.GetComponent<IslandReefGardens>();
            Physics.SyncTransforms();
            for (int radius = 18; radius <= 122; radius += 8)
            for (int i = 0; i < 12; i++)
            {
                var heading = Quaternion.Euler(0, i * 30, 0) * course;
                var point = center - heading * Vector3.forward * radius;
                if (reef && !(reef.DepthBelowSea(point) >= 2)) continue;
                if (Physics.CheckBox(point + Vector3.up * 2, new Vector3(3.6f, 3.9f, 6.5f),
                    heading, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                course = heading;
                return point;
            }
            return center - course * Vector3.forward * Mathf.Max(145, world.CurrentIsland.mapHalfSize * 2);
        }

        internal static YachtMarina ResolveDock(IslandController controller, EconomyManager economy)
        {
            var buildings = controller.islandScope.buildings;
            var metadata = controller.Metadata;
            if (metadata == null || metadata.dockOrder.Count == 0) return null;
            var editor = buildings.editor;
            var layout = editor.Session.Document;
            var complete = economy.Completed(metadata.islandId, layout);
            var asset = editor.FindDefinition(ArrivalDockDefinition.ItemId) as ArrivalDockDefinition;
            if (!asset) return null;
            Physics.SyncTransforms();
            YachtMarina TryDock(string id)
            {
                if (!ArrivalDockDefinition.IsDock(layout.Find(id)) || !complete.Includes(id) ||
                    !editor.TryGetNodeObject(id, out var go) || !go || !go.activeInHierarchy) return null;
                var pier = go.GetComponentInChildren<YachtMarina>();
                if (!pier || !pier.Berth || !asset.CheckSite(controller.world, pier.transform.position,
                    pier.transform.eulerAngles.y, out _)) return null;
                // Later construction may have obstructed a previously navigable berth.
                var center = pier.Berth.position - pier.transform.forward * 5 + Vector3.up * 2;
                foreach (var hit in Physics.OverlapBox(center, new Vector3(3.38f, 2.55f, 11f),
                    pier.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(go.transform) && hit.GetComponentInParent<NodeView>()) return null;
                foreach (var hit in Physics.OverlapCapsule(pier.transform.TransformPoint(0, 1.53f, -2.4f),
                    pier.transform.TransformPoint(0, 2.7f, -2.4f), .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(go.transform)) return null;
                return pier;
            }
            var preferred = TryDock(metadata.defaultDockId);
            if (preferred) return preferred;
            foreach (var id in metadata.dockOrder)
                if (id != metadata.defaultDockId && TryDock(id) is YachtMarina other) return other;
            return null;
        }

        float walkFov;
        bool released;
        public void ReleaseCamera()
        {
            if (released) return;
            released = true;
            if (sea is Component surface && surface) sea.SetVoyageTimeLag(0);
            if (eye)
            {
                Cursor.lockState = savedLock;
                Cursor.visible = savedVisible;
            }
            if (ship)
            {
                ship.gameObject.SetActive(false);
                Destroy(ship.gameObject);
                ship = null;
            }
            ReleaseWarmWater();
            if (!eye) return;
            // Restore the editor pose for walk mode to save, before the next render.
            eye.transform.SetPositionAndRotation(savedPosition, savedRotation);
            eye.fieldOfView = savedFov;
            eye.nearClipPlane = savedNear;
            if (orbit) orbit.enabled = restoreOrbit;
        }

        public async Awaitable HandOver()
        {
            if (!eye) return;
            walkFov = eye.fieldOfView;
            // Entry may finish after LateUpdate. Keep the deck pose until the first blend tick.
            eye.transform.SetPositionAndRotation(lastEye, lastLook);
            eye.fieldOfView = 68;
            handingOver = true;
            while (blend < 1) await Awaitable.NextFrameAsync(destroyCancellationToken);
        }

        void OnDestroy() => ReleaseCamera();
    }
}
