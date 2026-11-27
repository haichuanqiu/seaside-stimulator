using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class SunriseWatchSpot : ResidentItem, IIslandInteraction
    {
        [SerializeField] GodViewMarker marker;
        const int Capacity = 10;
        const int GroundMask = Physics.DefaultRaycastLayers & ~(1 << 4);
        sealed class Place
        {
            internal Vector3 feet;
            internal bool watching;
        }

        readonly Dictionary<IslandResident, Place> visitors = new(Capacity);
        internal static bool IsViewingHour(float hour) => hour >= 4.5f && hour <= 7.5f;
        protected override string ActivityTag => Nearby;
        public override float AttractionForAge(ResidentAge age) => 10f * base.AttractionForAge(age);
        internal override bool DiscoverableBy(IslandResident actor) => IsViewingHour(actor.island.Hour) && visitors.Count < Capacity &&
            (actor.transform.position - transform.position).sqrMagnitude <= 55f * 55f;

        Vector3 ViewDirection(IslandResident actor)
        {
            var sun = actor.island.Sun;
            return sun && sun.transform.forward.y < 0 ? -sun.transform.forward : transform.forward;
        }

        protected override bool Plan(IslandResident actor)
        {
            if (!DiscoverableBy(actor) || !actor.CanNavigate || visitors.ContainsKey(actor)) return false;
            float spacing = Random.Range(2.2f, 3.1f);
            Vector3 towardSun = ViewDirection(actor);
            for (int i = 0; i < 36; i++)
            {
                Vector2 offset = Random.insideUnitCircle;
                Vector3 point = transform.position + transform.right * (offset.x * marker.viewingRadii.x) + transform.forward * (offset.y * marker.viewingRadii.y);
                if (!Physics.Raycast(point + Vector3.up * 2.5f, Vector3.down, out var ground, 5f, GroundMask, QueryTriggerInteraction.Ignore) ||
                    ground.normal.y < .72f || ground.point.y < actor.island.WaterHeight(ground.point) ||
                    !IslandResidents.Sample(ground.point, .45f, out var feet)) continue;
                if (!HasSpace(feet, spacing) || Physics.Raycast(feet + Vector3.up * 1.5f, towardSun, 60f, GroundMask, QueryTriggerInteraction.Ignore) ||
                    !actor.Route(feet, .2f)) continue;
                visitors.Add(actor, new Place { feet = feet });
                return true;
            }
            return false;
        }

        bool HasSpace(Vector3 feet, float spacing)
        {
            foreach (var place in visitors.Values)
                if (Vector3.ProjectOnPlane(feet - place.feet, Vector3.up).sqrMagnitude < spacing * spacing) return false;
            return true;
        }

        public override IEnumerator Use(IslandResident actor)
        {
            if (!visitors.TryGetValue(actor, out var place)) yield break;
            bool StillVisiting() => IsViewingHour(actor.island.Hour) && visitors.ContainsKey(actor) && actor.Doing(this);
            yield return actor.Travel(StillVisiting);
            if (!StillVisiting() || !actor.Arrived || (actor.transform.position - place.feet).sqrMagnitude > .8f * .8f) yield break;
            place.watching = true;
            for (float remaining = Random.Range(18f, 32f); remaining > 0 && StillVisiting(); remaining -= actor.Delta)
            {
                actor.FacePoint(actor.transform.position + ViewDirection(actor));
                yield return null;
            }
        }

        internal override ResidentActivityPose PoseFor(IslandResident actor, bool stationary) =>
            visitors.TryGetValue(actor, out var place) && place.watching
                ? new ResidentActivityPose { motion = WalkMotion.Watch, faceTarget = true } : default;

        public override void Cancel(IslandResident actor)
        {
            if (visitors.Remove(actor)) actor.StopRoute();
        }

        public void ResetInteraction(InteractionReset reason)
        {
            foreach (var actor in visitors.Keys)
                if (actor && actor.Doing(this)) actor.StopRoute();
            visitors.Clear();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ResetInteraction(InteractionReset.WalkEnded);
        }

    }
}
