using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal struct ResidentActivityPose
    {
        internal WalkMotion? motion;
        internal float rightHandRadius;
        internal bool faceTarget;
    }

    public abstract class ResidentActivity : ResidentAttraction, IWalkItemPose
    {
        public virtual WalkMotion? EntryClip => null;
        public virtual WalkMotion? ExitClip => null;
        internal virtual void ApplyPose(WalkAvatar avatar, Quaternion facing, WalkMotion motion) { }
        void IWalkItemPose.ApplyPose(WalkAvatar avatar, Quaternion facing, WalkMotion motion) => ApplyPose(avatar, facing, motion);
        internal virtual bool DiscoverableBy(IslandResident actor) => true;
        protected virtual bool Required => false;
        public bool TryPlan(IslandResident actor) => isActiveAndEnabled && actor.CanStartActivity &&
            (Required || Interest(actor.Age, actor.island.Hour) > 0f) && Plan(actor);
        protected abstract bool Plan(IslandResident actor);
        public abstract IEnumerator Use(IslandResident actor);
        public abstract void Cancel(IslandResident actor);
        internal virtual ResidentActivityPose PoseFor(IslandResident actor, bool stationary) => default;
    }
}
