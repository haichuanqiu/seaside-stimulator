using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal static class ResidentBuildingBindings
    {
        internal static void Bind(GameObject root, BuildingDefinition definition, BuildingNode node)
        {
            string role = definition && definition.HasTag(WalkLandmark.Residence)
                ? WalkLandmark.Residence : definition && definition.HasTag(WalkLandmark.Destination)
                ? WalkLandmark.Destination : null;
            if (role == null) return;
            // Preserve the approach point supplied by the prefab. Child save nodes are attached later.
            var marker = root.GetComponentsInChildren<WalkLandmark>(true).FirstOrDefault(m => m.HasTag(role));
            if (!marker)
            {
                marker = root.AddComponent<WalkLandmark>();
                marker.landmarkTag = role;
            }
            if (role == WalkLandmark.Residence)
            {
                marker.householdId = node.id;
                // A prefab may put its entrance marker below the root that receives saved furniture.
                if (marker.gameObject != root && !root.TryGetComponent<ResidentTimeScope>(out _))
                    root.AddComponent<ResidentTimeScope>().schedule = ResidentTimeScope.Schedule.Residence;
            }
        }
    }
}
