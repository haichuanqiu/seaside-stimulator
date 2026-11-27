using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ResidentAttractionMap : MonoBehaviour
    {
        ResidentAttractionArea[] areas;

        internal static ResidentAttractionMap ForIsland(Transform root)
        {
            if (!root.TryGetComponent<ResidentAttractionMap>(out var map))
                map = root.gameObject.AddComponent<ResidentAttractionMap>();
            return map;
        }

        internal void Initialize()
        {
            if (areas == null) Refresh();
        }

        [ContextMenu("Refresh island attractions")]
        public void Refresh()
        {
            areas = GetComponentsInChildren<ResidentAttractionArea>(true);
            foreach (var item in GetComponentsInChildren<ResidentAttraction>(true))
                item.RefreshAttraction();
        }

        internal ResidentTimeScope.Binding Resolve(Vector3 point)
        {
            areas ??= GetComponentsInChildren<ResidentAttractionArea>(true);
            ResidentAttractionArea normal = null, bonus = null;
            foreach (var area in areas)
            {
                if (!area || !area.isActiveAndEnabled || area.multiplierByHour == null || area.multiplierByHour.length == 0) continue;
                var best = area.additive ? bonus : normal;
                if ((best && area.priority < best.priority) || !area.Contains(point)) continue;
                if (best && area.priority == best.priority && area.HorizontalDistanceSquared(point) >= best.HorizontalDistanceSquared(point)) continue;
                if (area.additive) bonus = area;
                else normal = area;
            }
            return new ResidentTimeScope.Binding(ResidentTimeScope.Schedule.Outdoors,
                normal ? normal.multiplierByHour : null, bonus ? bonus.multiplierByHour : null);
        }
    }
}
