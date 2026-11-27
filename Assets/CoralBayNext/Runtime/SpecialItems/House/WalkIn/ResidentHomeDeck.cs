using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Attached to the deck slab. Its unit box is scaled with the actual platform.
    public sealed class ResidentHomeDeck : ResidentActivity
    {
        // Normal weights. The home-deck playtest used 70 and 18 respectively.
        const float DeckOutingWeight = 0f;
        internal const float FacilityMultiplier = 1f;

        public override float AttractionForAge(ResidentAge age) => DeckOutingWeight * base.AttractionForAge(age);
        internal Vector3 SurfaceCenter => transform.TransformPoint(Vector3.up * .5f);
        WalkRoom[] rooms;
        WalkLandmark roomOwner;

        bool Contains(WalkLandmark home, Vector3 point)
        {
            var local = transform.InverseTransformPoint(point);
            if (Mathf.Abs(local.x) > .5f || Mathf.Abs(local.z) > .5f ||
                Mathf.Abs(point.y - SurfaceCenter.y) > 1.2f) return false;
            if (roomOwner != home)
            {
                rooms = home.GetComponentsInChildren<WalkRoom>(true);
                roomOwner = home;
            }
            foreach (var room in rooms)
                if (room && room.isActiveAndEnabled && room.interior.Contains(
                    room.transform.InverseTransformPoint(point + Vector3.up * .4f))) return false;
            return true;
        }

        internal bool Serves(WalkLandmark home, WalkFacility facility)
        {
            var owner = facility.GetComponentInParent<WalkLandmark>();
            if (owner && owner.HasTag(WalkLandmark.Residence) && owner != home) return false;
            var seat = transform.InverseTransformPoint(facility.UsePosition);
            if (Mathf.Abs(seat.x) <= .5f && Mathf.Abs(seat.z) <= .5f)
                return Contains(home, facility.UsePosition);
            // A net can hang outside the platform with just one edge accessible from home.
            if (!facility.transform.IsChildOf(home.transform)) return false;
            for (int pair = 1; pair <= facility.ApproachPairs; pair++)
                if (Contains(home, facility.Approach(-pair)) || Contains(home, facility.Approach(pair))) return true;
            return false;
        }

        protected override bool Plan(IslandResident actor)
        {
            if (!actor.Home || !transform.IsChildOf(actor.Home.transform)) return false;
            for (int i = 0; i < 12; i++)
            {
                var point = transform.TransformPoint(new Vector3(Random.Range(-.46f, .46f), .5f, Random.Range(-.46f, .46f)));
                if (!IslandResidents.Sample(point, .4f, out var feet) || !Contains(actor.Home, feet)) continue;
                if (!Physics.Raycast(feet + Vector3.up * .22f, Vector3.down, out var hit, .48f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !hit.transform.IsChildOf(transform)) continue;
                if (actor.Route(feet, .15f)) return true;
            }
            return false;
        }

        public override IEnumerator Use(IslandResident actor)
        {
            yield return actor.Travel(() => this && isActiveAndEnabled && actor.Doing(this));
            if (!this || !isActiveAndEnabled || !actor.Arrived) yield break;
            actor.FacePoint(actor.transform.position * 2f - SurfaceCenter);
            for (float t = Random.Range(3f, 7f); t > 0 && this && isActiveAndEnabled; t -= actor.Delta)
                yield return null;
        }

        internal override ResidentActivityPose PoseFor(IslandResident actor, bool stationary) =>
            stationary && actor.Arrived ? new ResidentActivityPose { motion = WalkMotion.Watch } : default;
        public override void Cancel(IslandResident actor) => actor.StopRoute();
    }
}
