using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    public partial class IslandPlay
    {
        WalkSeat activeSeat;
        Vector3 seatEntry;
        Quaternion entryRotation;
        AnimatorCullingMode previousCulling;
        internal bool Seated=>!ReferenceEquals(activeSeat,null);
        bool Lying=>activeSeat && activeSeat.Motion==WalkMotion.Lie;
        bool UsingFacility=>Seated || Sliding;
        Quaternion RiderFacing=>Sliding?slideFacing:activeSeat.RiderRotation;
        Vector3 RiderHips=>Sliding?actor.position+slideFacing*Vector3.up*.16f:activeSeat.RiderHips;

        void SitDown(WalkSeat seat)
        {
            if(Seated || diving || jumpHeight>0 || !seat.TrySit(range,actor.position))return;
            activeSeat=seat;
            BeginRidePose();
            actor.position=seat.UsePosition;
            if(view.FirstPerson)yaw=seat.RiderRotation.eulerAngles.y;
            CameraPose();
        }

        void BeginRidePose()
        {
            BlendMotion(Sliding?slideMountTime:Lying?.56f:.40f,Sliding?.07f:.045f);
            seatEntry=actor.position;
            entryRotation=actor.rotation;
            route?.Clear();
            if(fishing>0){fishing=0;floatBob.SetActive(false);}
            pointerMode=false;
            SyncPointer();
            walker.enabled=false;
            if(heldObject)heldObject.SetActive(false);
            Show("pocketWatch",false);
            previousCulling=playerRig.cullingMode;
            playerRig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            playerRig.speed=1;
            playerRig.CrossFadeInFixedTime("idleClip",.16f,0);
        }

        internal void SeatInput(in PlayerInputFrame input)
        {
            if(!activeSeat || input.Interact || input.Jump || input.Cancel ||
               !activeSeat.ContinueSitting(range,Quaternion.Euler(0,yaw,0)*input.Movement,Time.deltaTime))
            {
                StandUp();
                CameraPose();
                return;
            }
            if(input.Perspective)ChangeView();
            if(Application.isFocused)
            {
                yaw+=input.Look.x*ResortView.Sensitivity;
                tilt=Mathf.Clamp(tilt-input.Look.y*ResortView.Sensitivity,view.FirstPerson?-85:-48,82);
                if(!view.FirstPerson)zoom=Mathf.Clamp(zoom*Mathf.Exp(-input.Scroll/120*.12f),1.65f,16);
            }
            actor.position=activeSeat.UsePosition;
            CameraPose();
        }

        Vector3 SeatCameraAnchor()
        {
            var back=RiderFacing*Quaternion.Euler(Sliding?-28:Lying?-77:0,0,0);
            return RiderHips+back*Vector3.up*(view.FirstPerson?.70f:.42f);
        }

        // Run after the idle clip. Rotate the visual rig about the pelvis, never
        // the controller capsule, so a swinging mount can move independently.
        void PoseOnSeat()
        {
            if(!activeSeat && !activeSlide){StandUp();return;}
            var facing=RiderFacing;
            var rig=playerRig.transform;
            var forward=Sliding?facing*Vector3.forward:Vector3.ProjectOnPlane(facing*Vector3.forward,Vector3.up).normalized;
            var right=facing*Vector3.right;
            var up=Vector3.Cross(forward,right).normalized;
            rig.rotation=facing*Quaternion.Euler(Sliding?-28:Lying?-77:0,0,0);
            Transform Bone(HumanBodyBones b)=>playerRig.GetBoneTransform(b);
            void Aim(Transform a,Transform b,Vector3 v)
            {
                a.rotation=Quaternion.FromToRotation(b.position-a.position,v)*a.rotation;
            }
            PoseSide(true);
            PoseSide(false);
            void PoseSide(bool left)
            {
                var thigh=Bone(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                var knee=Bone(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
                var foot=Bone(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                var outward=right*(left?-1f:1f);
                bool extend=Lying || Sliding;
                Aim(thigh,knee,forward+outward*.075f+up*(extend?.20f:-.035f));
                Aim(knee,foot,extend?forward-up*.21f:-up+forward*.08f);
                var arm=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                var elbow=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                var hand=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                Aim(arm,elbow,-rig.up+outward*.34f+rig.forward*.20f);
                Aim(elbow,hand,Lying?-rig.up+rig.forward*.12f:forward-up*.60f-outward*.30f);
            }
            rig.position+=RiderHips-Bone(HumanBodyBones.Hips).position;
        }

        void StandUp(Vector3? exit=null)
        {
            if(actor && actor.gameObject.activeInHierarchy)
                BlendMotion(Sliding?.27f:Lying?.52f:.36f,Sliding?0:.085f);
            if(Sliding)
            {
                if(activeSlide)activeSlide.EndRide(range);
                activeSlide=null;
                slideCooldown=Time.time+1.5f;
            }
            if(activeSeat)activeSeat.StandUp(range);
            activeSeat=null;
            if(!actor)return;
            destination=exit??seatEntry;
            actor.SetPositionAndRotation(destination,entryRotation);
            if(playerRig)
            {
                playerRig.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                playerRig.cullingMode=previousCulling;
            }
            if(walker)walker.enabled=true;
            jumpHeight=verticalSpeed=0;
            if(heldObject)heldObject.SetActive(true);
        }
    }
}
