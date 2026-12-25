using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    internal sealed class GuestStay
    {
        readonly Island island;
        readonly Facilities world;
        readonly Func<Vector3,Vector3> ground;
        public readonly Booking ticket;
        public Vector3 Direction {get;private set;}
        public event Action<Stay> Changed;
        public event Action<Booking> ServiceNotice;
        int revision=-1,index;
        List<Vector3> route;
        string routeKey;
        Vector3 destination;
        float idle=5;
        string dinnerParts;

        public GuestStay(Island island,Booking ticket,Func<Vector3,Vector3> ground)
        {
            this.island=island;world=island.facilities;this.ticket=ticket;this.ground=ground;
            if(ticket.phase is Stay.Invited or Stay.Relaxing)dinnerParts=Parts();
            world.Changed+=Reconcile;
        }
        public void Dispose()=>world.Changed-=Reconcile;
        string Parts()
        {
            var f=world.Plan(ticket);
            if(!world.Complete(f))return null;
            return string.Join("/",f.slots);
        }
        void ClearRoute()
        {
            ticket.transfer=false;routeKey=null;route=null;
            world.paths.Forget(ticket);
        }
        bool Walk(string key,Vector3 to,float dt,bool optional=false)
        {
            if(world.paths.teaching==ticket)return false;
            if(routeKey!=key||revision!=world.Revision||destination!=to||route==null&&!world.paths.Failed(ticket))
            {
                routeKey=key;revision=world.Revision;index=0;destination=to;
                route=world.paths.Find(ticket,key,to,optional);
            }
            if(route==null)return false;
            if(index==route.Count)return true;
            var goal=route[index];goal.y=ticket.position.y;
            var delta=goal-ticket.position;
            Direction=delta.normalized;
            ticket.position=ground(ticket.position+Vector3.ClampMagnitude(delta,dt*2.15f));
            ticket.transfer=ticket.position.y<-.25f && world.Host(Kind.Pier)?.service==true;
            if(ticket.transfer)ticket.position.y=.4f;
            if(delta.magnitude<=dt*2.15f+.001f)index++;
            return index==route.Count;
        }
        void Phase(Stay state)
        {
            ticket.phase=state;ticket.leg=0;
            ClearRoute();Changed?.Invoke(state);
        }
        bool Stand()
        {
            var b=ticket;
            var room=b.sleeping?world.Get(b.roomId):null;
            b.sleeping=b.leisure=false;b.usingId=null;
            ClearRoute();Direction=Vector3.zero;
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
                Stay.Sailing=>5,Stay.Arriving=>6+Mathf.Clamp(ticket.leg,0,3),Stay.Invited=>10,Stay.Relaxing=>11,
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
                b.usingId=null;ClearRoute();
                ServiceNotice?.Invoke(b);
            }
            if(!missing&&b.waiting)
            {
                b.waiting=false;ClearRoute();idle=0;

            }
            if(missing&&dt>0)
            {
                var hall=world.Host(Kind.Lobby);
                var goal=hall?.At(0,2.23f)??new Vector3(-151,0,17);
                if(Demonstration.Flat(b.position,goal)>.23f)
                    Walk("refuge/"+hall?.id,goal,dt);
            }
            return missing;
        }
        // Runs on a committed world edit even when the build camera pauses the clock.
        public void Reconcile()
        {
            var b=ticket;
            if(b.phase==Stay.Empty||b.BeforeBoat(island))return;
            if(world.paths.teaching==b)world.paths.Cancel();
            if(b.phase==Stay.Leaving)
            {
                if(world.Host(Kind.Pier)==null)Phase(Stay.Empty);
                return;
            }
            if(b.phase==Stay.Invited||b.phase==Stay.Relaxing)
            {
                var parts=Parts();
                if(world.Seat(b)==null||parts==null||dinnerParts!=null&&parts!=dinnerParts||
                    b.phase==Stay.Relaxing&&world.Seat(b).position!=b.position)
                {
                    b.diningSeconds=0;b.invitedSeat=null;b.phase=Stay.InRoom;
                    if(!Stand())return;
                }
                dinnerParts=parts;
            }
            else dinnerParts=null;
            var used=world.Get(b.usingId);
            if(b.leisure&&(used==null||world.Owner(used)!=null||used.position!=b.position)||
               b.sleeping&&(used==null||world.Bed(b)!=used||!world.RoomReady(world.Get(b.roomId))||used.position!=b.position))
            {
                if(!Stand())return;
                idle=.5f;
            }
            if(b.phase==Stay.Relaxing||b.phase==Stay.Invited)return;
            if(WaitForService())return;
            if(!b.leisure&&!b.sleeping&&b.phase!=Stay.Sailing&&world.Blocks(b.position))Stand();
        }
        void Rest(float dt)
        {
            var b=ticket;
            if(NeedsRoom)strolling=false;
            if(!NeedsRoom&&world.paths.Failed(b))ClearRoute();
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
                if(!Walk(key,bedside,dt))return;
                b.usingId=bed.id;b.sleeping=true;b.position=bed.position;
                ClearRoute();return;
            }
            if(b.leisure)return;
            if(strolling)
            {
                if(Walk("stroll",strollGoal,dt,true)||route==null)
                {
                    strolling=false;ClearRoute();idle=UnityEngine.Random.Range(1.5f,4f);
                }
                return;
            }
            if(b.usingId==null)
            {
                if((idle-=dt)>0)return;
                idle=8;
                var choices=island.plots.FindAll(p=>world.IsFurniture(p)&&world.rules.Get(p.kind).sit&&
                    !p.seated && world.Owner(p)==null&&!island.bookings.Exists(g=>g.usingId==p.id));
                if(choices.Count==0||UnityEngine.Random.value<.72f)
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
                b.usingId=choices[UnityEngine.Random.Range(0,choices.Count)].id;
            }
            var target=world.Get(b.usingId);
            if(target==null||world.Owner(target)!=null){b.usingId=null;ClearRoute();return;}
            if(Walk("idle/"+target.id,target.At(0,.8f),dt,true))
            {
                b.leisure=true;b.position=target.position;idle=12;ClearRoute();
            }
            else if(route==null){b.usingId=null;ClearRoute();}
        }
        float nextRoute;
        public bool Lead()
        {
            var b=ticket;
            if(b.phase!=Stay.InRoom || !b.request || island.Follower!=null || b.waiting || b.sleeping)return false;
            if(b.leisure && !Stand())return false;
            ClearRoute();
            b.usingId=b.invitedSeat=null;
            b.waitHere=strolling=false;
            island.escort=b;
            island.trackedQuest=b.id;
            nextRoute=0;
            return true;
        }

        public void PauseWish()
        {
            var b=ticket;
            if(island.escort==b)island.escort=null;
            bool seated=b.phase==Stay.Relaxing;
            b.phase=Stay.InRoom;
            b.waitHere=true;
            b.usingId=b.invitedSeat=dinnerParts=null;
            b.diningSeconds=0;
            Direction=Vector3.zero;
            ClearRoute();
            if(seated)Stand();
        }

        public bool Invite(Plot target)
        {
            var seat=world.InvitationSeat(ticket,target);
            if(seat==null)return false;
            island.escort=null;
            ticket.invitedSeat=seat.id;
            dinnerParts=Parts();
            Phase(Stay.Invited);
            return true;
        }

        void Follow(Vector3 player,float dt)
        {
            var delta=player-ticket.position;
            delta.y=0;
            if(delta.sqrMagnitude<1.15f*1.15f)
            {
                if(routeKey!=null)ClearRoute();
                return;
            }
            // Reuse the walkable path between samples instead of searching every frame.
            nextRoute-=dt;
            if(routeKey==null || (nextRoute<=0 && (route==null || index>=route.Count || (destination-player).sqrMagnitude>.36f)))
            {
                nextRoute=.4f;
                routeKey=null;
                destination=player;
            }
            if(routeKey!=null && route==null)return;
            Walk("escort",destination,dt*(delta.sqrMagnitude>16?2.5f:1.55f),true);
        }

        public void Advance(float seconds,Vector3 player)
        {
            var b=ticket;
            Direction=Vector3.zero;
            if(b.phase==Stay.Empty||b.BeforeBoat(island))return;
            if(b.phase>=Stay.InRoom&&b.phase<Stay.Leaving&&
               (island.day>b.departure||island.day==b.departure&&island.hour>=10))
            {
                if(island.escort==b)island.escort=null;
                b.waiting=b.request=b.waitHere=false;
                b.invitedSeat=null;
                b.phase=Stay.Leaving;
                world.Release(b);
                island.money+=900;island.visits++;
                Phase(Stay.Leaving);
            }
            var pier=world.Host(Kind.Pier);
            if(b.phase==Stay.Leaving)
            {
                if(b.sleeping||b.leisure||b.usingId!=null||routeKey==null&&world.Blocks(b.position))
                {
                    if(!Stand())return;
                }
                if(pier==null||Walk("exit/"+pier.id,pier.position,seconds))Phase(Stay.Empty);
                return;
            }
            if(b.phase==Stay.InRoom||b.phase==Stay.Finished)
            {
                if(island.Follower==b){Follow(player,seconds);return;}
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
                    Direction=(pier.position-b.seaStart).normalized;
                    if(island.day==b.arrival&&island.hour<14)
                        b.position=Vector3.Lerp(b.seaStart,new Vector3(pier.position.x,.4f,pier.position.z),
                            Mathf.InverseLerp(13.75f,14,island.hour));
                    else {b.position=ground(pier.position);Phase(Stay.Arriving);}
                    return;
                }
                var hall=world.Host(Kind.Lobby);
                var room=world.Get(b.roomId);
                var target=b.leg switch{
                    0=>hall.At(0,3.6f),
                    1=>world.Reception+hall.Rotation*Vector3.forward*1.2f,
                    2=>hall.At(1.6f,3.6f),
                    _=>room.At(3,0)};
                if(!Walk(hall.id+"/"+b.leg+"/"+(b.leg==3?room.id:""),target,seconds))return;
                if(++b.leg<4)return;
                if(b.arrival<=0){b.arrival=island.day;b.departure=island.day+2;}
                Phase(Stay.InRoom);return;
            }
            var seat=world.Seat(b);
            if(seat==null){Reconcile();return;}
            if(b.phase==Stay.Invited)
            {
                strolling=false;

                if((b.leisure||b.sleeping)&&!Stand())return;
                b.usingId=null;dinnerParts??=Parts();
                if(!Walk(world.Plan(b).id+"/"+seat.id+"/seat",seat.At(.81f,0),seconds))return;
                b.position=seat.position;b.usingId=seat.id;b.diningSeconds=0;
                Phase(Stay.Relaxing);
            }
            else if(b.phase==Stay.Relaxing)
            {
                b.diningSeconds+=seconds;
                if(b.diningSeconds<8)return;
                if(!Stand())return;
                island.FinishRequest(b);
                Changed?.Invoke(b.phase);
            }
        }
    }
}
