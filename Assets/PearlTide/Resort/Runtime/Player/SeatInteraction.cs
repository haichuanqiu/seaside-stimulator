using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreSeatInteractionController
    {
        readonly IslandPlay _owner;
        internal ShoreSeatInteractionController(IslandPlay _owner) => this._owner = _owner;

        AnimatorCullingMode previousCulling;

        internal void SitDown(WalkSeat seat)
        {
            if(_owner.Seated || _owner.diving || _owner.jumpHeight>0 || !seat.TrySit(_owner.range,_owner.actor.position))return;
            _owner.activeSeat=seat;
            BeginRidePose();
            _owner.actor.position=seat.UsePosition;
            if(_owner.view.FirstPerson)_owner.yaw=seat.RiderRotation.eulerAngles.y;
            _owner.PlayLoopFeature.CameraPose();
        }

        internal void BeginRidePose()
        {
            _owner.BlendMotion(_owner.Sliding?_owner.slideMountTime:_owner.Lying?.56f:.40f,_owner.Sliding?.07f:.045f);
            _owner.seatEntry=_owner.actor.position;
            _owner.entryRotation=_owner.actor.rotation;
            _owner.route?.Clear();
            if(_owner.fishing>0){_owner.fishing=0;_owner.floatBob.SetActive(false);}
            _owner.pointerMode=false;
            _owner.SyncPointer();
            _owner.walker.enabled=false;
            if(_owner.heldObject)_owner.heldObject.SetActive(false);
            _owner.ShoreUIFeature.Show("pocketWatch",false);
            previousCulling=_owner.playerRig.cullingMode;
            _owner.playerRig.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            _owner.playerRig.speed=1;
            _owner.playerRig.CrossFadeInFixedTime("idleClip",.16f,0);
        }

        internal Vector3 SeatCameraAnchor()
        {
            var back=_owner.RiderFacing*Quaternion.Euler(_owner.Sliding?-28:_owner.Lying?-77:0,0,0);
            return _owner.RiderHips+back*Vector3.up*(_owner.view.FirstPerson?.70f:.42f);
        }

        // Run after the idle clip. Rotate the visual rig about the pelvis, never
        // the controller capsule, so a swinging mount can move independently.
        internal void PoseOnSeat()
        {
            if(!_owner.activeSeat && !_owner.activeSlide){StandUp();return;}
            PoseRider(_owner.RiderFacing,_owner.RiderHips,_owner.Lying || _owner.Sliding);
        }

        internal void PoseRider(Quaternion facing,Vector3 hips,bool extend,Transform paddle=null)
        {
            var rig=_owner.playerRig.transform;
            var forward=_owner.Sliding?facing*Vector3.forward:Vector3.ProjectOnPlane(facing*Vector3.forward,Vector3.up).normalized;
            var right=facing*Vector3.right;
            var up=Vector3.Cross(forward,right).normalized;
            rig.rotation=facing*Quaternion.Euler(_owner.Sliding?-28:_owner.Lying?-77:0,0,0);
            Transform Bone(HumanBodyBones b)=>_owner.playerRig.GetBoneTransform(b);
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

                Aim(thigh,knee,forward+outward*.075f+up*(extend?.20f:-.035f));
                Aim(knee,foot,extend?forward-up*.21f:-up+forward*.08f);
                var arm=Bone(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                var elbow=Bone(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                var hand=Bone(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                if(paddle)
                {
                    var grip=paddle.TransformPoint(left?-.36f:.36f,0,0);
                    grip+=Bone(HumanBodyBones.Hips).position-hips;
                    var reach=grip-arm.position;
                    var bend=Vector3.ProjectOnPlane(outward*.5f-up,reach).normalized;
                    float upper=Vector3.Distance(arm.position,elbow.position),lower=Vector3.Distance(hand.position,elbow.position);
                    float along=(upper*upper-lower*lower+reach.sqrMagnitude)/(2*Mathf.Max(.001f,reach.magnitude));
                    Aim(arm,elbow,reach.normalized*along+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along)));
                    Aim(elbow,hand,grip-elbow.position);
                    return;
                }
                Aim(arm,elbow,-rig.up+outward*.34f+rig.forward*.20f);
                Aim(elbow,hand,_owner.Lying?-rig.up+rig.forward*.12f:forward-up*.60f-outward*.30f);
            }
            rig.position+=hips-Bone(HumanBodyBones.Hips).position;
        }

        internal void StandUp(Vector3? exit=null)
        {
            if(_owner.actor && _owner.actor.gameObject.activeInHierarchy)
                _owner.BlendMotion(_owner.Sliding?.27f:_owner.Lying?.52f:.36f,_owner.Sliding?0:.085f);
            if(_owner.Sliding)
            {
                if(_owner.activeSlide)_owner.activeSlide.EndRide(_owner.range);
                _owner.activeSlide=null;
                _owner.slideCooldown=Time.time+1.5f;
            }
            if(_owner.activeSeat)_owner.activeSeat.StandUp(_owner.range);
            _owner.activeSeat=null;
            if(!_owner.actor)return;
            _owner.destination=exit??_owner.seatEntry;
            _owner.actor.SetPositionAndRotation(_owner.destination,_owner.entryRotation);
            if(_owner.playerRig)
            {
                _owner.playerRig.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                _owner.playerRig.cullingMode=previousCulling;
            }
            if(_owner.walker)_owner.walker.enabled=true;
            _owner.jumpHeight=_owner.verticalSpeed=0;
            if(_owner.heldObject)_owner.heldObject.SetActive(true);
        }
    }
}
