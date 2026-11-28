using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class ExclusiveWalkFacility : WalkFacility
    {
        Component owner;
        protected Component User => owner;
        bool inUse;
        
        internal override bool InUse => owner && inUse;
        internal override bool AvailableTo(Component actor) => base.AvailableTo(actor) && (!owner || owner == actor);
        protected override bool ReservedFor(IslandResident actor) => this && isActiveAndEnabled && Configured && owner == actor && actor && actor.Doing(this);
        internal override bool UsedBy(Component actor) => InUse && owner == actor;
        internal override bool Reserve(Component actor)
        {
            if (!actor || !AvailableTo(actor)) return false;
            owner = actor;
            return true;
        }

        internal override bool Begin(Component actor, Vector3 position)
        {
            if (InUse || Vector3.Distance(position, UsePosition) > Reach || !Reserve(actor)) return false;
            inUse = true;
            OnBegin();
            return true;
        }

        // Returns true when the facility has completed its interaction.
        internal override bool Step(Component actor, Vector3 input, float dt) =>
            !UsedBy(actor) || Advance(input, dt);

        internal override void Release(Component actor)
        {
            if (owner == actor) ClearUse();
        }

        public override void ResetInteraction(InteractionReset reason) => ClearUse();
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
