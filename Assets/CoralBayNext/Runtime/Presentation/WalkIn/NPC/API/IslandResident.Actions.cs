using UnityEngine;
using System.Collections;
using UnityEngine.AI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandResident
    {
        internal WalkLandmark Home { get; private set; }
        public ResidentAge Age => age;
        internal IslandResidents island;
        internal NavMeshAgent agent;
        internal WalkAvatar avatar;
        internal Transform visual;
        public IItemHands Hands => avatar;

        // The item owns reservation, physics and release. Stop moving it as soon as ownership changes.
        public IEnumerator PickUpItem(Transform item, Vector3 from, ItemGrip grip, System.Func<bool> stillHeld) =>
            TransferItem(item, from, grip, false, stillHeld);

        public IEnumerator PlaceItem(Transform item, Vector3 destination, ItemGrip grip, System.Func<bool> stillHeld) =>
            TransferItem(item, destination, grip, true, stillHeld);
        float nextSocial;
        internal bool ReadyToSocialize => Time.time >= nextSocial;
        internal void RestFromSocializing(float seconds) => nextSocial = Mathf.Max(nextSocial, Time.time + seconds);
        public void FacePoint(Vector3 point) => look = point - transform.position;
        internal bool Swimming { get; private set; }
        internal ResidentItem Item => activeActivity as ResidentItem;
        internal Vector3 MarkerPosition => Bone(HumanBodyBones.Head).position + Vector3.up * .48f;

        internal void SetRunning(bool value)
        {
            if (running == value) return;
            running = value;
            agent.speed = running ? runSpeed : walkSpeed * wadingRate;
        }

        internal IslandResident partner { get; private set; }

        internal bool CanStartActivity => isActiveAndEnabled && !activeActivity && !partner && !indoors;
        internal bool CanJoin => available && CanStartActivity;

        internal bool Doing(ResidentActivity activity) => activeActivity == activity;

        internal bool TryPairWith(IslandResident other, ResidentActivity activity,
            System.Func<bool> approach = null, ResidentActivity replacing = null, bool wave = false)
        {
            if (!activity || !isActiveAndEnabled || partner || !other || other == this ||
                !other.isActiveAndEnabled || other.partner || other.indoors ||
                !(other.CanJoin || (replacing && other.Doing(replacing)))) return false;
            if (approach != null && !approach()) return false;
            if (approach == null) other.StopRoute();
            partner = other;
            other.partner = this;
            other.partnerActivity = activity;
            if (wave) other.WaveToPartner();
            return true;
        }

        internal void EndPair(ResidentActivity activity, float cooldown)
        {
            if (!partner || partner.partner != this ||
                (partnerActivity != activity && partner.partnerActivity != activity)) return;
            var other = partner;
            ClearPartner(cooldown);
            other.ClearPartner(cooldown);
        }

        void ClearPartner(float cooldown)
        {
            RestFromSocializing(cooldown);
            StopRoute();
            SetRunning(false);
            partner = null;
            partnerActivity = null;
            watching = false;
            waveRemaining = 0;
        }
        const float WaveDuration = 1.15f;
        float waveRemaining;
        internal bool WavingTo(IslandResident other) => partner == other && waveRemaining > 0;

        internal void WaveToPartner()
        {
            look = partner.transform.position - transform.position;
            waveRemaining = WaveDuration;
            agent.isStopped = true;
        }

        internal bool watching;

        internal Vector3 look;

        internal bool arrived;
        public bool Arrived => arrived;

        internal bool Paused => island.player && (island.player.Paused || island.player.MenuOpen);
        internal float Delta => Paused ? 0 : Mathf.Min(Time.deltaTime, .1f);

        internal bool InWater => waterDepth > .18f;

        public IEnumerator Rest(float seconds)
        {
            while (seconds > 0) { seconds -= Delta; yield return null; }
        }

        public bool CanNavigate => agent && agent.isOnNavMesh;
        public bool HasRoute => CanNavigate && agent.hasPath;
        public bool CanWalkDirectlyTo(Vector3 point) => CanNavigate && !agent.Raycast(point, out _);

        internal void RunForRoute(float distance)
        {
            float length = 0;
            var previous = transform.position;
            foreach (var corner in agent.path.corners)
            {
                length += Vector3.Distance(previous, corner);
                previous = corner;
            }
            SetRunning(length >= distance);
        }

        public bool Route(Vector3 target, float radius = 1.2f) => TrySetRoute(target, radius);

        public IEnumerator Travel() => FollowRoute(null);

        internal IEnumerator Travel(System.Func<bool> stillOwnsRoute) => FollowRoute(stillOwnsRoute);

        internal bool RouteBeside(IslandResident other)
        {
            var offset = Vector3.ProjectOnPlane(transform.position - other.transform.position, Vector3.up).normalized;
            if (offset.sqrMagnitude < .01f) offset = other.visual.forward;
            return Route(other.transform.position + offset * 1.7f, .65f);
        }

        internal bool CanSeeNeighbor(IslandResident other)
        {
            var eye = Vector3.up * 1.4f;
            return !Physics.Linecast(transform.position + eye, other.transform.position + eye,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal IEnumerator FollowInteractionPath(System.Func<bool> stillValid, params Vector3[] points) => FollowWaypoints(stillValid, points);

        internal bool Sees(Component item)
        {
            return !Physics.Linecast(transform.position + Vector3.up * 1.35f, item.transform.position,
                out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(item.transform);
        }
    }
}
