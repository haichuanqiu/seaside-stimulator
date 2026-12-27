using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreSlideInteractionController
    {
        readonly IslandPlay _owner;
        internal ShoreSlideInteractionController(IslandPlay _owner) => this._owner = _owner;

        internal bool StartSlide(WalkSlide slide,bool automatic)
        {
            if(_owner.UsingFacility || _owner.diving || Time.time<_owner.slideCooldown || !_owner.walker.enabled ||
                !slide.Launch(_owner.range,_owner.actor.position,automatic))return false;
            _owner.activeSlide=slide;
            _owner.slideMountTime=automatic?.22f:.35f;
            _owner.slideStarts=Time.time+_owner.slideMountTime;
            _owner.SeatInteractionFeature.BeginRidePose();
            _owner.actor.position=slide.UsePosition;
            _owner.slideFacing=Quaternion.LookRotation(slide.Direction,slide.transform.up);
            _owner.yaw=_owner.slideFacing.eulerAngles.y;
            _owner.tilt=18;
            _owner.PlayLoopFeature.CameraPose();
            return true;
        }
    }
}
