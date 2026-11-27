using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ResidentConversation : ResidentActivity
    {
        IslandResident host, guest;
        protected override bool UsesAttractionAreas => false;

        public override float AttractionForAge(ResidentAge age) => 2f * base.AttractionForAge(age);

        bool CanInvite(IslandResident actor, IslandResident other) =>
            other && other != actor && other.CanJoin && !other.InWater && other.ReadyToSocialize &&
            (actor.transform.position - other.transform.position).sqrMagnitude <= 100f &&
            other.TryGetComponent<ResidentConversation>(out var conversation) && conversation.isActiveAndEnabled &&
            conversation.Interest(other.Age, actor.island.Hour) > 0;

        internal override bool DiscoverableBy(IslandResident actor)
        {
            if (actor.InWater || !actor.ReadyToSocialize) return false;
            foreach (var other in actor.island.guests)
                if (CanInvite(actor, other)) return true;
            return false;
        }

        protected override bool Plan(IslandResident actor)
        {
            if (host || actor.InWater || !actor.ReadyToSocialize) return false;
            foreach (var other in actor.island.guests)
            {
                if (!CanInvite(actor, other) || !actor.CanSeeNeighbor(other) || !actor.RouteBeside(other) ||
                    !actor.TryPairWith(other, this)) continue;
                host = actor;
                guest = other;
                return true;
            }
            return false;
        }

        public override IEnumerator Use(IslandResident actor)
        {
            yield return actor.Travel(() => host == actor && guest && actor.partner == guest);
            if (host == actor && guest && actor.arrived &&
                Vector3.Distance(guest.transform.position, actor.transform.position) <= 2.8f)
                yield return Exchange(actor, guest, 3);
        }

        // A ball game can finish with these same conversational gestures while it still owns the pair.
        internal static IEnumerator Exchange(IslandResident first, IslandResident second, int turns)
        {
            try
            {
                for (int turn = 0; turn < turns && second && first.partner == second && second.partner == first; turn++)
                {
                    first.FacePoint(second.transform.position);
                    second.FacePoint(first.transform.position);
                    first.watching = turn % 2 == 0;
                    second.watching = !first.watching;
                    (first.watching ? second : first).avatar.Play(WalkMotion.Talk);
                    for (float t = Random.Range(1.5f, 3f); t > 0 && second && first.partner == second; t -= first.Delta)
                        yield return null;
                }
            }
            finally
            {
                first.watching = false;
                if (second && (!second.partner || second.partner == first)) second.watching = false;
            }
        }

        void OnDisable() { if (host) Cancel(host); }

        public override void Cancel(IslandResident actor)
        {
            if (!host || (actor != host && actor != guest)) return;
            host.EndPair(this, 14f);
            host = guest = null;
        }
    }
}
