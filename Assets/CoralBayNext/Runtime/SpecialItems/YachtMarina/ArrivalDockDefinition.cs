using CoralBayNext.Model.Buildings;
using CoralBayNext.Simulation;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName = "Coral Bay Next/Arrival dock")]
    public sealed class ArrivalDockDefinition : BuildingItemDefinition
    {
        public const string ItemId = "arrival-dock";
        [Min(.1f)] public float minimumDepth = 2f;

        public static bool IsDock(BuildingNode node) => node is ItemNode item && item.itemId == ItemId;

        public bool CheckSite(ArrivalIslandWorld world, Vector3 origin, float yaw, out string reason)
        {
            reason = GameText.Get("ArrivalDockDefinition.CheckSite");
            if (!world || !world.EnvironmentTransform || world.SeaSurface == null) return false;
            var reef = world.EnvironmentTransform.GetComponent<IslandReefGardens>();
            if (!reef || Mathf.Abs(origin.y - world.SeaSurface.MeanSeaLevel) > .05f) return false;
            var rotation = Quaternion.Euler(0, yaw, 0);
            if (!DockClearance.Fits((x, z) => reef.DepthBelowSea(origin + rotation * new Vector3(x, 0, z)), minimumDepth))
            {
                reason = GameText.Format("ArrivalDockDefinition.CheckSite.2", minimumDepth);
                return false;
            }
            reason = null;
            return true;
        }
    }
}
