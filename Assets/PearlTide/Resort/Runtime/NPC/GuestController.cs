using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace PearlResort
{
    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class GuestController : MonoBehaviour
    {
        sealed class Visit
        {
            public BodyTransition blend;
            public bool sitting,sleeping;
            public readonly PearlTide.Presentation.ShoreContact contact=new();
            public Label bubble;
            public int last=-1;
            public GuestStay stay;
            public Transform actor;
            public Animator rig;
            public GameObject ferry;
        }
        bool showStatus=true;
        IslandPlay owner;
        Island data;
        Func<Vector3,Vector3> ground;
        Func<GameObject> boat;
        Action<Stay> changed;
        readonly List<Visit> visits=new();

        internal void Initialize(IslandPlay session,Island island,Func<Vector3,Vector3> surface,Func<GameObject> createBoat,Action<Stay> notify)
        {
            owner=session;data=island;ground=surface;boat=createBoat;changed=notify;
            visits.Clear();
            data.bookings.RemoveAll(b=>b.phase==Stay.Empty);
            foreach(var b in data.bookings)Spawn(b);
        }
        internal void Spawn(Booking b)
        {
            var actor=Instantiate(owner.visitor,owner.transform).transform;
            actor.name=b.name;
            var rig=actor.GetComponentInChildren<Animator>();
            if(rig)rig.applyRootMotion=false;
            var stay=new GuestStay(data,b,ground,actor);
            stay.Changed+=changed;stay.ServiceNotice+=owner.GuestServiceNotice;
            visits.Add(new Visit{stay=stay,actor=actor,rig=rig,ferry=boat(),blend=new BodyTransition(rig)});
        }
        internal GuestStay StayFor(Booking b)=>visits.Find(v=>v.stay.ticket==b)?.stay;
        void Update()
        {
            if(!owner||!owner.Ready||owner.SimulationPaused)return;
            for(int i=visits.Count-1;i>=0;i--)
            {
                var v=visits[i];
                v.stay.Advance(Time.deltaTime,owner.Position);
                // Capture the previous visible pose before the next Animator evaluation.
                var b=v.stay.ticket;
                bool sitting=b.leisure && v.stay.Chair;
                if(sitting!=v.sitting || b.sleeping!=v.sleeping)
                {
                    if(v.actor.gameObject.activeInHierarchy && (v.actor.position-b.position).sqrMagnitude<9)
                        v.blend.Begin(b.sleeping || v.sleeping?.52f:.38f,.055f);
                    else v.blend.Clear();
                    v.sitting=sitting;
                    v.sleeping=b.sleeping;
                }
                if(v.stay.ticket.phase!=Stay.Empty)continue;
                v.contact.Release();v.bubble?.RemoveFromHierarchy();v.stay.Dispose();Destroy(v.actor.gameObject);Destroy(v.ferry);
                data.bookings.Remove(v.stay.ticket);
                visits.RemoveAt(i);
            }
        }
        void OnDestroy()
        {
            foreach(var v in visits)v.stay.Dispose();
        }
        static void Pose(Visit v,Vector3 hipsTarget,float seat)
        {
            var rig=v.rig;
            if(!rig||!rig.isHuman)
            {
                v.actor.position+=Vector3.up*(seat-.75f);return;
            }
            void Aim(HumanBodyBones start,HumanBodyBones end,Vector3 direction)
            {
                var a=rig.GetBoneTransform(start);var b=rig.GetBoneTransform(end);
                if(a&&b)a.rotation=Quaternion.FromToRotation(b.position-a.position,direction)*a.rotation;
            }
            Aim(HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,v.actor.forward);
            Aim(HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,v.actor.forward);
            Aim(HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,Vector3.down);
            Aim(HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,Vector3.down);
            var hips=rig.GetBoneTransform(HumanBodyBones.Hips);
            if(hips)v.actor.position+=hipsTarget-hips.position;
        }
        void OnDisable()
        {
            foreach(var v in visits)v.contact.Release();
        }

        void LateUpdate()
        {
            if(!owner||!owner.Ready)
            {
                foreach(var v in visits)v.contact.Release();
                return;
            }
            if(Keyboard.current?.f8Key.wasPressedThisFrame==true)showStatus=!showStatus;
            var layer=owner.GetComponent<UIDocument>().rootVisualElement.Q("playLayer");
            foreach(var v in visits)
            {
                var b=v.stay.ticket;
                if(b.BeforeBoat(data.day,data.hour))
                {
                    v.contact.Release();v.actor.gameObject.SetActive(false);v.ferry.SetActive(false);
                    if(v.bubble!=null)v.bubble.style.display=DisplayStyle.None;
                    continue;
                }
                bool sailing=b.phase==Stay.Sailing||b.transfer;
                v.ferry.SetActive(sailing);
                v.actor.gameObject.SetActive(b.phase!=Stay.Empty);
                v.actor.position=b.position;
                if(owner.OnOuting && owner.Outings.Guest==b)
                {
                    v.contact.Release();
                    v.actor.rotation=owner.Outings.Facing;
                    IslandPlay.Animate(v.rig,owner.Outings.Walking?2f:0);
                    if(owner.Outings.Hips is Vector3 hips)Pose(v,hips,.5f);
                    v.blend.Apply();
                    continue;
                }
                if(v.bubble==null)
                {
                    v.bubble=new Label{pickingMode=PickingMode.Ignore};
                    v.bubble.AddToClassList("guestBubble");layer.Add(v.bubble);
                }
                var point=owner.eye.WorldToViewportPoint(b.position+Vector3.up*(b.sleeping?1.3f:2.1f));
                bool visible=showStatus && (b.id!=data.trackedQuest || data.Follower==b || IslandPlay.Distance(owner.Position,b.position)<2.25f) && point.z>0&&point.x>0&&point.x<1&&point.y>0&&point.y<1;
                v.bubble.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
                if(visible)
                {
                    int state=data.Follower==b?-2:b.waitHere?-3:v.stay.Activity;
                    if(v.last!=state){v.bubble.text=b.name+" · "+(state==-2?"跟随中":state==-3?"等你回来":owner.GuestActivity(state));v.last=state;}
                    v.bubble.style.left=Length.Percent(point.x*100);
                    v.bubble.style.top=Length.Percent((1-point.y)*100);
                }
                var dir=v.stay.Direction;
                v.actor.rotation=dir!=Vector3.zero?Quaternion.LookRotation(dir):Quaternion.Euler(0,v.actor.eulerAngles.y,0);
                if(sailing)v.ferry.transform.SetPositionAndRotation(b.position-Vector3.up*.4f,v.actor.rotation);
                IslandPlay.Animate(v.rig,!sailing&&dir!=Vector3.zero?2.15f:0);
                var used=data.facilities.Get(b.usingId);
                if(sailing || b.phase==Stay.Empty || b.sleeping || b.leisure)
                    v.contact.Release();
                else v.contact.Present(v.actor,b.position,true,false,v.actor.forward);
                if(used!=null && b.sleeping)
                {
                    v.actor.rotation=used.Rotation*Quaternion.Euler(-90,0,0);
                    v.actor.position=used.At(0,.88f)+Vector3.up*.76f;
                }
                else if(b.leisure && v.stay.Chair)
                {
                    v.actor.rotation=v.stay.Chair.RiderRotation;
                    Pose(v,v.stay.Chair.RiderHips,v.stay.Chair.height);
                }
                v.blend.Apply();
            }
        }
    }
}
