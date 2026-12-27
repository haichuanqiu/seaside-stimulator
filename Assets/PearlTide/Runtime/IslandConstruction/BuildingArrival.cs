using PearlTide.Model.Buildings;
using System.Linq;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Only construction can inspect a pending layout. The voyage receives a berth pose.
    public sealed class BuildingArrival
    {
        readonly BuildingDocument layout;
        readonly IslandBuildingStateManager owner;
        BuildingArrival(IslandBuildingStateManager owner, BuildingDocument layout)
        {
            this.owner = owner;
            this.layout = layout;
        }
        internal static async Awaitable<BuildingArrival> Prepare(IslandBuildingStateManager owner, ArrivalIslandDefinition island)
        {
            var document=await owner.ReadAsync(island);
            return new BuildingArrival(owner,document);
        }

        internal bool NeedsVoyage => layout.nodes.Count >= ArrivalPolicy.LargeLayout;
        internal Awaitable Restore(ArrivalIslandDefinition island, Transform root, System.Action<float> progress) =>
            owner.LoadAsync(island, root, layout, progress);

        internal bool TryBerth(ArrivalIslandWorld world, EconomyManager economy, ref Vector3 end, ref Quaternion course)
        {
            var buildings = owner.WorldData;
            var islandRoot = world.worldRoot.transform;
            if (!layout.nodes.Any(ArrivalDockDefinition.IsDock)) return false;
            if (buildings.Find(ArrivalDockDefinition.ItemId) is not ArrivalDockDefinition asset || !asset.prefab) return false;
            var pier = asset.prefab.GetComponentInChildren<YachtMarina>(true);
            if (!pier || !pier.Berth) return false;
            string id = world.CurrentIsland.islandId;
            var complete = new CompletedLayout(layout,key=>economy.IsPending(id,key));
            PearlTide.Simulation.IslandMetadata metadata;
            try { metadata = new IslandMetadataStore(IslandSaveSlot.ConstructionRoot, id).Read(); }
            catch (System.Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException or System.UnauthorizedAccessException or System.ArgumentException)
            {
                metadata = new PearlTide.Simulation.IslandMetadata { islandId = id };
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
                return true;
            }
            return false;
        }

        internal static YachtMarina ResolveDock(IslandController controller, EconomyManager economy)
        {
            var buildings = controller.islandScope.buildings;
            var metadata = controller.Metadata;
            if (metadata == null || metadata.dockOrder.Count == 0) return null;
            var editor = buildings.editor;
            var layout = editor.Session.Document;
            var complete = new CompletedLayout(layout,key=>economy.IsPending(metadata.islandId,key));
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

    }
}
