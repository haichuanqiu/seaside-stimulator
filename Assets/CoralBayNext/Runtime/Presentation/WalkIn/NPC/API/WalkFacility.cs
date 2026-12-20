using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Separately targetable seats on a facility with a shared physical collider.
    internal interface IWalkFacilityAim
    {
        bool RaycastUseArea(Ray ray, float limit, out RaycastHit hit);
    }

    public abstract class WalkFacility : ResidentItem, IIslandInteraction
    {
        [Min(0), Tooltip("Base attraction of this facility before age and time preferences.")]
        public float attraction = 1f;
        public override float AttractionForAge(ResidentAge age) => attraction * base.AttractionForAge(age);
        public virtual string UseName => gameObject.name;
        public virtual string UseAction => GameText.Get("WalkFacility.UseAction");
        public virtual string Controls => GameText.Get("WalkFacility.Controls");
        public virtual bool UseWhenAimed => true;
        public virtual bool Configured => true;
        protected override string ActivityTag => Facility;
        internal virtual Quaternion UseRotation => Quaternion.LookRotation(Direction, transform.up);
        internal virtual Vector3? HipAnchor => null;
        internal virtual Vector3 PositionFor(Component rider) => UsePosition;
        internal virtual Vector3 DirectionFor(Component rider) => Direction;
        internal virtual Quaternion RotationFor(Component rider) => UseRotation;
        internal virtual Vector3? HipFor(Component rider) => HipAnchor;
        internal virtual Vector3? PlayerEyePosition => HipAnchor is Vector3 hips
            ? hips + UseRotation * (Motion == WalkMotion.Lie ? new Vector3(0, .32f, -.72f) : Vector3.up * .78f)
            : (Vector3?)null;
        public virtual bool CanHostResident => true;
        public virtual Vector3? ResidentExit => null;
        public virtual Vector3? PlayerExit => null;
        public virtual float VisitDuration => 12f;
        public virtual Vector3 ResidentInput(float elapsed) => Vector3.zero;

        protected override bool Plan(IslandResident actor)
        {
            if (!AvailableTo(actor) || (UsePosition - actor.transform.position).sqrMagnitude > 35f * 35f ||
                !CanHostResident) return false;
            for (int pair = 1; pair <= ApproachPairs; pair++)
                if ((RouteToApproach(actor, Approach(-pair)) || RouteToApproach(actor, Approach(pair))) && Reserve(actor)) return true;
            return false;
        }

        internal virtual int ApproachPairs => 1;
        protected virtual bool RouteToApproach(IslandResident actor, Vector3 point) => actor.Route(point, 1.4f);

        public override System.Collections.IEnumerator Use(IslandResident actor)
        {
            yield return actor.Travel(() => ReservedFor(actor));
            if (!ReservedFor(actor) || !actor.Arrived || !Begin(actor, actor.transform.position)) yield break;
            yield return Ride(actor);
        }

        protected System.Collections.IEnumerator Ride(IslandResident actor)
        {
            float elapsed = 0;
            while (this && UsedBy(actor))
            {
                elapsed += actor.Delta;
                bool finished = Step(actor, ResidentInput(elapsed), actor.Delta);
                actor.visual.position = PositionFor(actor);
                actor.look = DirectionFor(actor);
                if (finished || elapsed >= VisitDuration) break;
                yield return null;
            }
            if (this && UsedBy(actor) && ResidentExit is Vector3 exit && IslandResidents.Sample(exit, 2f, out var end))
                actor.agent.Warp(end);
        }

        public override void Cancel(IslandResident actor) => Release(actor);
        public abstract Vector3 UsePosition { get; }
        public virtual Vector3 Direction => transform.forward;
        public virtual Vector3 Approach(int side) => UsePosition + transform.right * side * .85f;
        public virtual float Reach => 2.4f;
        public abstract WalkMotion Motion { get; }

        internal virtual bool UsesHands => false;
        internal abstract bool InUse { get; }
        internal virtual bool AvailableTo(Component actor) => actor && isActiveAndEnabled && Configured &&
            (!(actor is IslandResident resident) || Interest(resident.Age, resident.island.Hour) > 0);
        internal abstract bool Reserve(Component actor);
        protected abstract bool ReservedFor(IslandResident actor);
        internal abstract bool UsedBy(Component actor);
        internal abstract bool Begin(Component actor, Vector3 position);
        internal abstract bool Step(Component actor, Vector3 input, float dt);
        internal abstract void Release(Component actor);
        public abstract void ResetInteraction(InteractionReset reason);
    }
}
