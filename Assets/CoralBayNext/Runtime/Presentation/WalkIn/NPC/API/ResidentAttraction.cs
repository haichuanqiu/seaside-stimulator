using UnityEngine;

namespace CoralBayNext.Presentation
{
    public enum ResidentAge { Child, Youth, Adult }

    [System.Serializable]
    public sealed class ResidentAgeInterest
    {
        [Min(0)] public float child = 1f;
        [Min(0)] public float youth = 1f;
        [Min(0)] public float adult = 1f;

        public float For(ResidentAge age) => Mathf.Max(0f,
            age == ResidentAge.Child ? child : age == ResidentAge.Youth ? youth : adult);
    }

    public abstract class ResidentAttraction : MonoBehaviour
    {
        [Tooltip("Base attraction for each age group. Zero excludes that group.")]
        public ResidentAgeInterest ageInterest = new();

        ResidentTimeScope.Binding schedule;
        bool scheduleBound;
        protected virtual bool UsesAttractionAreas => true;
        protected virtual void Start()
        {
            if (!scheduleBound) RefreshAttraction();
        }

        // Call after placing or relocating this item. Ordinary movement keeps its spawn assignment.
        public void RefreshAttraction()
        {
            if (!ResidentTimeScope.TryResolve(transform, out schedule) && UsesAttractionAreas &&
                GetComponentInParent<ResidentAttractionMap>(true) is { } map)
                schedule = map.Resolve(transform.position);
            scheduleBound = true;
        }

        public virtual float AttractionForAge(ResidentAge age) => ageInterest.For(age);
        public float TimeMultiplier(float hour)
        {
            if (!scheduleBound) RefreshAttraction();
            return schedule.Evaluate(hour);
        }

        public float Interest(ResidentAge age, float hour) => AttractionForAge(age) * TimeMultiplier(hour);
    }
}
