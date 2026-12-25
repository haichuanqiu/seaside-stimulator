using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    public partial class IslandPlay
    {
        WalkSlide activeSlide;
        Quaternion slideFacing;
        float slideCooldown;
        float slideMountTime,slideStarts;
        internal bool Sliding=>!ReferenceEquals(activeSlide,null);

        internal bool AutoSlide()=>Looking && interactions.Entrance && StartSlide(interactions.Entrance,true);

        bool StartSlide(WalkSlide slide,bool automatic)
        {
            if(UsingFacility || diving || Time.time<slideCooldown || !walker.enabled ||
                !slide.Launch(range,actor.position,automatic))return false;
            activeSlide=slide;
            slideMountTime=automatic?.22f:.35f;
            slideStarts=Time.time+slideMountTime;
            BeginRidePose();
            actor.position=slide.UsePosition;
            slideFacing=Quaternion.LookRotation(slide.Direction,slide.transform.up);
            yaw=slideFacing.eulerAngles.y;
            tilt=18;
            CameraPose();
            return true;
        }

        internal void SlideInput(in PlayerInputFrame input)
        {
            if(!activeSlide || !activeSlide.RideActive(range))
            {
                StandUp();
                CameraPose();
                return;
            }
            if(input.Perspective)ChangeView();
            // Settle at the lip before accelerating, especially when boarding from the deck.
            float dt=Mathf.Min(Time.deltaTime,Time.time-slideStarts);
            if(dt<=0){CameraPose();return;}
            bool complete=activeSlide.AdvanceRide(range,dt,out var point,out slideFacing);
            actor.position=point;
            yaw=Mathf.LerpAngle(yaw,slideFacing.eulerAngles.y,1-Mathf.Exp(-9*dt));
            if(!complete){CameraPose();return;}

            var direction=Vector3.ProjectOnPlane(slideFacing*Vector3.forward,Vector3.up).normalized;
            var exit=point+direction*.65f;
            var shore=seatEntry;
            if(direction.sqrMagnitude>.001f)entryRotation=Quaternion.LookRotation(direction);
            StandUp(exit);
            float ground=Ground(exit);
            if(exit.y<=0 && ground<=-SwimEntry)
            {
                EnterWater(exit);
                lastShore=shore;
                SwimView();
                return;
            }
            // An elevated outlet drops back into normal capsule movement.
            if(exit.y<ground)actor.position=destination=new Vector3(exit.x,ground,exit.z);
            verticalSpeed=-2;
            CameraPose();
        }
    }
}
