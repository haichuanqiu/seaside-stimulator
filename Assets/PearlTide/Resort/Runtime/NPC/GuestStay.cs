using System;
using UnityEngine;

namespace PearlResort
{
    internal sealed class GuestStay
    {
        readonly Island island;
        readonly Facilities world;
        readonly Func<Vector3,Vector3> ground;
        public readonly Booking ticket;
        public Vector3 Direction => motion.Direction;
        public event Action<Stay> Changed;
        public event Action<Booking> ServiceNotice;
        readonly GuestMotion motion;
        float idle=5;

        readonly Transform actor;
        internal PearlTide.Presentation.DiningChair Chair {get;private set;}
        public GuestStay(Island island,Booking ticket,Func<Vector3,Vector3> ground,Transform actor)
        {
            this.actor=actor;
            if(ticket.leisure){ticket.leisure=false;ticket.usingId=null;}
            this.island=island;world=island.facilities;this.ticket=ticket;this.ground=ground;
            motion = new GuestMotion(world, world.paths, ticket, ground);
            world.Changed+=Reconcile;
        }
        public void Dispose(){ReleaseSeat();world.Changed-=Reconcile;}
        void ReleaseSeat()
        {
            if(Chair)Chair.StandUp(actor);
            Chair=null;
        }
        void Phase(Stay state)
        {
            ticket.phase=state;ticket.leg=0;
            motion.ClearRoute();
            switch(state)
            {
                case Stay.Arriving: island.messages.Arrive(island,ticket);break;
                case Stay.InRoom: island.messages.CheckIn(island,ticket);break;
                case Stay.Leaving: island.messages.Leave(island,ticket);break;
            }
            Changed?.Invoke(state);
        }
        bool Stand()
        {
            var b=ticket;
            var room=b.sleeping?world.Get(b.roomId):null;
            ReleaseSeat();b.sleeping=b.leisure=false;b.usingId=null;
            motion.ClearRoute();
            Vector3 point;
            // Reverse the final sleep transition. The bed centre is a pose, not walkable ground.
            if(room!=null&&!world.Blocks(room.At(.6f,0)))
            {
                b.position=ground(room.At(.6f,0));return true;
            }
            if(world.recovery.TryStand(b.position,out point,b))
            {
                b.position=ground(point);return true;
            }
            b.phase=Stay.Empty;b.request=false;b.waiting=false;
            world.Release(b);ServiceNotice?.Invoke(b);
            return false;
        }
        bool Housing()=>world.RoomReady(world.Get(ticket.roomId));
        bool strolling;
        Vector3 strollGoal;
        public int Activity=>world.paths.teaching==ticket?0:world.paths.Failed(ticket)?1:ticket.waiting?(Direction==Vector3.zero?2:17):
            ticket.sleeping?3:ticket.leisure?4:ticket.phase switch{
                Stay.Sailing=>5,Stay.Arriving=>6+Mathf.Clamp(ticket.leg,0,3),
                Stay.Leaving=>12,_=>NeedsRoom?13:strolling?14:ticket.usingId!=null?15:16};
        bool NeedsRoom=>island.hour>=21||island.hour<7;
        bool WaitForService(float dt=0)
        {
            var b=ticket;
            bool incoming=b.phase==Stay.Arriving||b.phase==Stay.Sailing;
            bool missing=incoming?(!world.Available||!Housing()):
                NeedsRoom&&!Housing();
            if(missing&&!b.waiting)
            {
                b.waiting=true;
                if(incoming){b.phase=Stay.Arriving;b.leg=0;}
                strolling=false;
                if((b.leisure||b.sleeping)&&!Stand())return true;
                b.usingId=null;motion.ClearRoute();
                ServiceNotice?.Invoke(b);
            }
            if(!missing&&b.waiting)
            {
                b.waiting=false;motion.ClearRoute();idle=0;

            }
            if(missing&&dt>0)
            {
                var hall=world.Host(Kind.Lobby);
                var goal=hall?.At(0,2.23f)??new Vector3(-151,0,17);
                if(Demonstration.Flat(b.position,goal)>.23f)
                    motion.Walk("refuge/"+hall?.id,goal,dt);
            }
            return missing;
        }
        // Runs on a committed world edit even when the build camera pauses the clock.
        public void Reconcile()
        {
            var b=ticket;
            if(b.phase==Stay.Empty||b.BeforeBoat(island.day,island.hour))return;
            if(world.paths.teaching==b)world.paths.Cancel();
            if(b.phase==Stay.Leaving)
            {
                if(world.Host(Kind.Pier)==null)Phase(Stay.Empty);
                return;
            }
            var used=world.Get(b.usingId);
            if(b.leisure&&(!Chair||!Chair.isActiveAndEnabled||Chair.transform.position!=b.position)||
               b.sleeping&&(used==null||world.Bed(b)!=used||!world.RoomReady(world.Get(b.roomId))||used.position!=b.position))
            {
                if(!Stand())return;
                idle=.5f;
            }
            if(WaitForService())return;
            if(!b.leisure&&!b.sleeping&&b.phase!=Stay.Sailing&&world.Blocks(b.position))Stand();
        }
        void Rest(float dt)
        {
            var b=ticket;
            if(NeedsRoom)strolling=false;
            if(!NeedsRoom&&world.paths.Failed(b))motion.ClearRoute();
            if(b.sleeping)
            {
                if(!NeedsRoom)Stand();
                return;
            }
            if(b.leisure&&(NeedsRoom||(idle-=dt)<=0))
            {
                if(!Stand())return;
                idle=8;return;
            }
            if(NeedsRoom)
            {
                var bed=world.Bed(b);
                var room=world.Get(b.roomId);
                var bedside=room.At(.6f,0);
                string key=room.id+"/bed/"+bed.id;
                if(!motion.Walk(key,bedside,dt))return;
                b.usingId=bed.id;b.sleeping=true;b.position=bed.position;
                motion.ClearRoute();return;
            }
            if(b.leisure)return;
            if(strolling)
            {
                if(motion.Walk("stroll",strollGoal,dt,true)||!motion.HasRoute)
                {
                    strolling=false;motion.ClearRoute();idle=UnityEngine.Random.Range(1.5f,4f);
                }
                return;
            }
            if(!Chair)
            {
                if((idle-=dt)>0)return;
                idle=8;
                if(UnityEngine.Random.value>=.72f)Chair=PearlTide.Presentation.DiningChair.FreeSeat(actor,actor.parent.parent);
                if(!Chair)
                {
                    idle=1;
                    for(int i=0;i<12;i++)
                    {
                        var offset=UnityEngine.Random.insideUnitCircle*15;
                        if(offset.sqrMagnitude<16)continue;
                        var point=b.position+new Vector3(offset.x,0,offset.y);
                        point.y=world.terrain(point);
                        if(point.y<.15f||world.Blocks(point))continue;
                        strollGoal=point;strolling=true;break;
                    }
                    return;
                }
            }
            if(!Chair || !Chair.isActiveAndEnabled){ReleaseSeat();motion.ClearRoute();return;}
            var at=Chair.transform.position;
            if(motion.Walk("idle/"+Chair.GetInstanceID(),at+Chair.transform.forward*.8f,dt,true))
            {
                if(Chair.ReserveVisitor(actor)){b.leisure=true;b.position=at;idle=12;}
                else ReleaseSeat();
                motion.ClearRoute();
            }
            else if(!motion.HasRoute){ReleaseSeat();b.usingId=null;motion.ClearRoute();}
        }
        public bool Lead()
        {
            var b=ticket;
            island.Ideas.Refresh();
            if(!GuestWish.CanLead(island,b))return false;
            if(b.leisure && !Stand())return false;
            motion.ClearRoute();
            ReleaseSeat();b.usingId=null;
            b.waitHere=strolling=false;
            island.escort=b;
            island.trackedQuest=b.id;

            return true;
        }

        public void PauseWish()
        {
            var b=ticket;
            if(!GuestWish.Pause(island,b))return;
            motion.ClearRoute();
        }

        // Boats share one berth. Keep the approach order stable across a save or clock jump.
        void ApproachPier(Vector3 pier,float seconds)
        {
            var berth=new Vector3(pier.x,.4f,pier.z);
            var approach=ticket.seaStart-berth;
            motion.Face(-approach);
            float gap=0;
            foreach(var other in island.bookings)
            {
                if(other==ticket)break;
                if(other.BeforeBoat(island.day,island.hour) || other.waiting || world.paths.Failed(other))continue;
                if(other.phase==Stay.Sailing)gap+=4f;
                else if(other.phase==Stay.Arriving && other.leg==0 && Demonstration.Flat(other.position,pier)<2.5f)
                    gap+=4f;
            }
            float remaining=island.day==ticket.arrival?1-Mathf.InverseLerp(13.75f,14,island.hour):0;
            var goal=berth+approach.normalized*Mathf.Max(gap,approach.magnitude*remaining);
            ticket.position=Vector3.MoveTowards(ticket.position,goal,seconds*6f);
            if(gap>0 || remaining>0 || (ticket.position-berth).sqrMagnitude>.001f)return;
            ticket.position=ground(pier);
            Phase(Stay.Arriving);
        }

        public void Advance(float seconds,Vector3 player)
        {
            var b=ticket;
            motion.Face(Vector3.zero);
            if(b.phase==Stay.Empty||b.BeforeBoat(island.day,island.hour))return;
            if(b.phase>=Stay.InRoom&&b.phase<Stay.Leaving&&
               (island.day>b.departure||island.day==b.departure&&island.hour>=10))
            {
                if(island.escort==b)island.escort=null;
                b.waiting=b.request=b.waitHere=false;
                b.phase=Stay.Leaving;
                world.Release(b);
                ResortPayments.CheckOut(island);island.visits++;
                Phase(Stay.Leaving);
            }
            var pier=world.Host(Kind.Pier);
            if(b.phase==Stay.Leaving)
            {
                if(b.sleeping||b.leisure||b.usingId!=null||!motion.HasDestination&&world.Blocks(b.position))
                {
                    if(!Stand())return;
                }
                if(pier==null||motion.Walk("exit/"+pier.id,pier.position,seconds))Phase(Stay.Empty);
                return;
            }
            if(b.phase==Stay.InRoom||b.phase==Stay.Finished)
            {
                if(island.Follower==b){motion.Follow(player,seconds);return;}
                if(b.waitHere && !NeedsRoom && !b.waiting)return;
                if(NeedsRoom)b.waitHere=false;
                if(!WaitForService(seconds))Rest(seconds);
                return;
            }
            if(b.phase==Stay.Sailing||b.phase==Stay.Arriving)
            {
                if(b.phase==Stay.Arriving&&WaitForService(seconds))return;
                if(b.phase==Stay.Sailing&&pier==null){WaitForService(seconds);return;}
                if(b.phase==Stay.Sailing)
                {
                    ApproachPier(pier.position,seconds);
                    return;
                }
                var hall=world.Host(Kind.Lobby);
                var room=world.Get(b.roomId);
                var target=b.leg switch{
                    0=>hall.At(0,3.6f),
                    1=>world.Reception+hall.Rotation*Vector3.forward*1.2f,
                    2=>hall.At(1.6f,3.6f),
                    _=>room.At(3,0)};
                if(!motion.Walk(hall.id+"/"+b.leg+"/"+(b.leg==3?room.id:""),target,seconds))return;
                if(++b.leg<4)return;
                if(b.arrival<=0){b.arrival=island.day;b.departure=island.day+2;}
                Phase(Stay.InRoom);return;
            }
        }
    }
}
