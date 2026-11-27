using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ResidentTimeScope : MonoBehaviour
    {
        public enum Schedule { Inherit, Outdoors, Residence, Custom }

        [Tooltip("Applies to this object and its descendants. Inherit continues the search at the parent.")]
        public Schedule schedule = Schedule.Inherit;
        [Tooltip("Island hour (0–24) to attraction multiplier. An empty custom curve inherits the parent schedule.")]
        public AnimationCurve customMultiplier = new();

        internal readonly struct Binding
        {
            readonly Schedule schedule;
            readonly AnimationCurve curve;
            readonly AnimationCurve bonus;
            internal Binding(Schedule schedule, AnimationCurve curve = null, AnimationCurve bonus = null)
            {
                this.schedule = schedule;
                this.curve = curve;
                this.bonus = bonus;
            }
            internal float Evaluate(float islandHour)
            {
                float hour = Mathf.Repeat(islandHour, 24f);
                float baseline = curve != null ? Mathf.Max(0f, curve.Evaluate(hour)) : DefaultMultiplier(hour, schedule == Schedule.Residence);
                return baseline + (bonus != null ? Mathf.Max(0f, bonus.Evaluate(hour)) : 0f);
            }
        }

        internal static bool TryResolve(Transform item, out Binding binding)
        {
            for (var node = item; node; node = node.parent)
            {
                if (node.TryGetComponent<ResidentTimeScope>(out var scope))
                {
                    if (!scope.enabled) continue;
                    switch (scope.schedule)
                    {
                        case Schedule.Outdoors:
                        case Schedule.Residence:
                            binding = new Binding(scope.schedule);
                            return true;
                        case Schedule.Custom when scope.customMultiplier != null && scope.customMultiplier.length > 0:
                            binding = new Binding(Schedule.Custom, scope.customMultiplier);
                            return true;
                    }
                    continue;
                }
                if (node.TryGetComponent<WalkLandmark>(out var landmark) &&
                    landmark.enabled && landmark.HasTag(WalkLandmark.Residence))
                {
                    binding = new Binding(Schedule.Residence);
                    return true;
                }
            }
            binding = default;
            return false;
        }

        static float DefaultMultiplier(float hour, bool residence)
        {
            float daylight = Mathf.SmoothStep(0f, 1f,
                Mathf.Min(Mathf.InverseLerp(5.5f, 8f, hour), Mathf.InverseLerp(21f, 17f, hour)));
            return residence ? Mathf.Lerp(1f, .25f, daylight) : Mathf.Lerp(.15f, 1f, daylight);
        }
    }
}
