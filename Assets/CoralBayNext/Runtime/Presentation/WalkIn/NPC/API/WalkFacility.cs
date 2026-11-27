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
        public virtual string UseAction => "使用";
        public virtual string Controls => "F / 空格 离开";
        public virtual bool UseWhenAimed => true;
        public virtual bool Configured => true;
        protected override string ActivityTag => Facility;
        internal virtual Quaternion UseRotation => Quaternion.LookRotation(Direction, transform.up);
        internal virtual Vector3? HipAnchor => null;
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
                actor.visual.position = UsePosition;
                actor.look = Direction;
                if (finished || elapsed >= VisitDuration) break;
                yield return null;
            }
            if (this && UsedBy(actor) && ResidentExit is Vector3 exit && IslandResidents.Sample(exit, 2f, out var end))
                actor.agent.Warp(end);
        }

        public override void Cancel(IslandResident actor) => Release(actor);
        Component owner;
        protected Component User => owner;
        internal virtual bool UsesHands => false;
        bool inUse;
        internal bool Occupied => owner;
        internal bool InUse => owner && inUse;
        internal virtual bool AvailableTo(Component actor) => isActiveAndEnabled && Configured && (!owner || owner == actor) &&
            (!(actor is IslandResident resident) || Interest(resident.Age, resident.island.Hour) > 0);
        protected bool ReservedFor(IslandResident actor) => this && isActiveAndEnabled && Configured && owner == actor && actor && actor.Doing(this);
        internal bool UsedBy(Component actor) => InUse && owner == actor;
        public abstract Vector3 UsePosition { get; }
        public virtual Vector3 Direction => transform.forward;
        public virtual Vector3 Approach(int side) => UsePosition + transform.right * side * .85f;
        public virtual float Reach => 2.4f;
        public abstract WalkMotion Motion { get; }

        internal bool Reserve(Component actor)
        {
            if (!actor || !AvailableTo(actor)) return false;
            owner = actor;
            return true;
        }

        internal bool Begin(Component actor, Vector3 position)
        {
            if (InUse || Vector3.Distance(position, UsePosition) > Reach || !Reserve(actor)) return false;
            inUse = true;
            OnBegin();
            return true;
        }

        // Returns true when the facility has completed its interaction.
        internal bool Step(Component actor, Vector3 input, float dt) =>
            !UsedBy(actor) || Advance(input, dt);

        internal void Release(Component actor)
        {
            if (owner == actor) ClearUse();
        }

        public virtual void ResetInteraction(InteractionReset reason) => ClearUse();
        protected void ClearUse()
        {
            if (owner is IslandResident resident && resident && resident.Doing(this)) resident.StopRoute();
            if (inUse) OnEnd();
            owner = null;
            inUse = false;
        }
        protected override void OnDisable() { base.OnDisable(); ClearUse(); }
        protected virtual void OnBegin() { }
        protected virtual void OnEnd() { }
        protected virtual bool Advance(Vector3 input, float dt) => false;
    }
}
