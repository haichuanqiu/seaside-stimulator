using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // Identity comes only from a preset or an explicitly placed plan. Rebinding never creates a facility.
    internal sealed class Facilities
    {
        readonly Island island;
        public readonly FacilityCatalog rules;
        public readonly FacilityStore store;
        readonly Dictionary<string,Plot> objects=new();
        readonly Dictionary<string,Facility> assigned=new();
        public readonly FacilityRoutes paths;
        public readonly Func<Vector3,float> terrain;
        public event Action Changed;
        public int Revision {get;private set;}
        public readonly ActorRecovery recovery;
        public Facilities(Island data,FacilityCatalog definitions,FacilityStore save,Func<Vector3,float> floor,PearlTide.Presentation.ShoreService[] services=null)
        {
            island=data;rules=definitions;store=save;terrain=floor;
            paths=new FacilityRoutes(this,save.routes);
            recovery=new ActorRecovery(this,data);
            foreach(var p in data.plots)Register(p);
            if(data.facilityVersion==0)
            {
                foreach(var p in data.plots.ToArray())
                    if(Structure(p.kind))Create(p);
            }
            else if(data.facilityVersion==1)
            {
                foreach(var room in data.plots.ToArray())if(room.kind==Kind.Room)Furnish(room);
            }
            data.facilityVersion=2;
            ImportServices(services);
            foreach(var b in data.bookings)
            {
                if(string.IsNullOrEmpty(b.id))b.id=Id();
                if(string.IsNullOrEmpty(b.roomId)&&b.room>=0)b.roomId=RoomAt(b.room)?.id;
            }
            Resolve();
        }
        // Transient operating points are rebuilt on island entry and after editing.
        // Only booking references persist. No structural meshes or layouts are copied.
        void ImportServices(PearlTide.Presentation.ShoreService[] services)
        {
            if(services==null)return;
            foreach(var point in services)
            {
                var kind=point.role switch {
                    PearlTide.Presentation.ShoreRole.Pier=>Kind.Pier,
                    PearlTide.Presentation.ShoreRole.Reception=>Kind.Lobby,
                    PearlTide.Presentation.ShoreRole.Suite=>Kind.Room,
                    _=>Kind.Home
                };
                var p=new Plot{kind=kind,id=point.key,position=point.position,yaw=point.yaw,service=true};
                island.plots.Add(p);Register(p);
                if(kind==Kind.Home){p.position=point.destination;continue;}
                var f=new Facility{kind=kind,id=p.id,owner=p.id,origin=p.position,yaw=p.yaw,service=true};
                store.buildings.Add(f);
                if(kind==Kind.Pier)continue;
                var use=new Plot{kind=kind==Kind.Lobby?Kind.Counter:Kind.Bed,id=p.id+"/use",
                    position=point.destination,yaw=p.yaw,service=true,parentId=p.id};
                Register(use);
                f.slots[0]=use.id;
            }
        }
        internal void RefreshServices(PearlTide.Presentation.ShoreService[] services)
        {
            foreach(var p in island.plots)
                if(p.service){objects.Remove(p.id);objects.Remove(p.id+"/use");}
            island.plots.RemoveAll(p=>p.service);
            store.buildings.RemoveAll(f=>f.service);
            ImportServices(services);
            Resolve();
        }
        public static string Id()=>Guid.NewGuid().ToString("N");
        static bool Structure(Kind k)=>k==Kind.Lobby||k==Kind.Room||k==Kind.Pier;
        void Register(Plot p)
        {
            if(p.kind==Kind.Shell)return;
            if(string.IsNullOrEmpty(p.id))p.id=Id();
            objects.Add(p.id,p);
        }
        void Create(Plot p)
        {
            store.buildings.Add(new Facility{id=Id(),owner=p.id,kind=p.kind,origin=p.position,yaw=p.yaw});
            Furnish(p);
        }
        void Furnish(Plot p)
        {
            var f=Building(p);
            for(int i=0;i<Count(f);i++)
            {
                var item=new Plot{kind=Rule(f,i).example,position=Spot(f,i),yaw=Rotation(f,i),parentId=p.id};
                island.plots.Add(item);Register(item);
            }
            // Furnish once when the hall is placed. Loose furniture never occupies a required slot.
            if(p.kind!=Kind.Lobby)return;
            foreach(var part in rules.lounge)
            {
                var item=new Plot{kind=part.kind,position=p.position+p.Rotation*part.offset,
                    yaw=p.yaw+part.yaw,parentId=p.id};
                island.plots.Add(item);Register(item);
            }
        }
        public void Placed(Plot p)
        {
            Register(p);
            if(Structure(p.kind))Create(p);
            Resolve();
        }
        public void Removed(List<Plot> items)
        {
            foreach(var p in items)
            {
                objects.Remove(p.id);
                store.routes.RemoveAll(r=>Array.IndexOf(r.key.Split('/'),p.id)>=0);
                store.buildings.RemoveAll(f=>f.owner==p.id);
            }
            Resolve();
        }
        public void Moved(Plot p)
        {
            var f=Building(p);
            if(f!=null){f.origin=p.position;f.yaw=p.yaw;}
            Resolve();
        }
        public bool IsChild(Plot p,string id)
        {
            for(int i=0;i<objects.Count&&p!=null;i++)
            {
                if(string.IsNullOrEmpty(p.parentId))return false;
                if(p.parentId==id)return true;
                p=Get(p.parentId);
            }
            return false;
        }
        public Booking Pending=>island.bookings.Find(b=>b.id==placing&&b.request&&Plan(b)==null);
        string placing;
        public void Select(Booking b)=>placing=b.id;
        public void PlacePlan(Plot p)
        {
            if(Pending==null)throw new InvalidOperationException();
            store.plans.Add(new Facility{id=Id(),owner=placing,kind=Kind.Dinner,origin=p.position,yaw=p.yaw});
            placing=null;Resolve();
        }
        public void Release(Booking b)
        {
            var plan=Plan(b);
            if(plan!=null)store.routes.RemoveAll(r=>r.key.StartsWith(plan.id+"/",StringComparison.Ordinal));
            store.plans.RemoveAll(f=>f.owner==b.id);
            store.dinners.RemoveAll(f=>f.owner==b.id);
            paths.Forget(b);
            Resolve();
        }
        public Facility Plan(Booking b)=>b==null?null:store.dinners.Find(f=>f.owner==b.id)??store.plans.Find(f=>f.owner==b.id);
        public Plot Get(string id)=>!string.IsNullOrEmpty(id)&&objects.TryGetValue(id,out var p)?p:null;
        public Plot RoomAt(int n)
        {
            foreach(var p in island.plots)if(p.kind==Kind.Room&&n--==0)return p;
            return null;
        }
        public Plot Host(Kind k)=>Get(store.buildings.Find(f=>f.kind==k)?.owner);
        public Facility Building(Plot p)=>p==null?null:store.buildings.Find(f=>f.owner==p.id);
        public Plot Desk=>Get(store.buildings.Find(f=>f.kind==Kind.Lobby)?.slots[0]);
        public Vector3 Reception
        {
            get
            {
                var f=Building(Host(Kind.Lobby));
                var second=Get(f.slots[1]);
                return second==null?Desk.position:Desk.position*.4f+second.position*.6f;
            }
        }
        public bool RoomReady(Plot p)=>p!=null&&Complete(Building(p));
        public bool Ready(Kind k)=>k==Kind.Lobby?Desk!=null:k==Kind.Room?
            store.buildings.Exists(f=>f.kind==k&&Complete(f)):Host(k)!=null;
        public bool Available=>Ready(Kind.Pier)&&Ready(Kind.Lobby)&&Ready(Kind.Room);
        public Kind Repair(Kind k)
        {
            var f=Building(Host(k));
            if(f!=null)for(int i=0;i<Count(f);i++)if(Get(f.slots[i])==null)return Example(f,i);
            return k;
        }
        public Facility Owner(Plot p)=>p?.id!=null&&assigned.TryGetValue(p.id,out var f)?f:null;
        public Kind? Interaction(Plot p)
        {
            var f=Owner(p);
            return f!=null&&Complete(f)?f.kind:null;
        }
        public static int Count(Facility f)=>f.service?0:f.kind switch {Kind.Lobby=>1,Kind.Room=>2,Kind.Dinner=>4,_=>0};
        public bool Complete(Facility f)
        {
            if(f==null)return false;
            for(int i=0;i<Count(f);i++)if(Get(f.slots[i])==null)return false;
            return true;
        }
        // A plan is only a construction aid. Only the player's explicit choice reserves a seat.
        public Plot InvitationSeat(Booking b,Plot selected)
        {
            if(b==null || selected==null || b!=island.Follower || Get(selected.id)!=selected)return null;
            var f=Owner(selected);
            if(f==null || f.kind!=Kind.Dinner || f.owner!=b.id || !Complete(f))return null;
            if(selected.id!=f.slots[0] && selected.id!=f.slots[1] && selected.id!=f.slots[2])return null;
            bool Free(string id)=>!Get(id).seated && !island.bookings.Exists(g=>g!=b && (g.usingId==id||g.invitedSeat==id));
            if(selected.id!=f.slots[0])return Free(selected.id)?selected:null;
            return Free(f.slots[1])?Get(f.slots[1]):Free(f.slots[2])?Get(f.slots[2]):null;
        }
        public Plot Seat(Booking b)
        {
            if(b==null || string.IsNullOrEmpty(b.invitedSeat))return null;
            var f=Plan(b);
            return Complete(f) && (f.slots[1]==b.invitedSeat || f.slots[2]==b.invitedSeat)?Get(b.invitedSeat):null;
        }
        public Plot Bed(Booking b)=>Get(Building(Get(b.roomId))?.slots[0]);
        public Booking Guest(Plot p)=>island.bookings.Find(b=>b.id==Owner(p)?.owner);
        public bool IsFurniture(Plot p)=>p.kind>=Kind.Counter&&p.kind!=Kind.Dinner&&!p.Structure;
        public Vector3 Extent(Plot p)=>rules.Get(p.kind).size*.5f;
        public bool Blocks(Vector3 at)
        {
            foreach(var p in objects.Values)
            {
                if(p.service)continue;
                if(Mathf.Abs(at.x-p.position.x)>5||Mathf.Abs(at.z-p.position.z)>5)continue;
                if(p.cabin!=null&&p.cabin.Blocks(at))return true;
                if(!IsFurniture(p)&&p.kind!=Kind.Chair&&p.kind!=Kind.Palm&&p.kind!=Kind.Shade)continue;
                if(p.kind==Kind.Candle||p.kind==Kind.Lantern)continue;
                var h=IsFurniture(p)?Extent(p):Vector3.one*.6f;
                var local=p.Local(at);
                if(Mathf.Abs(local.x)<h.x+.18f&&Mathf.Abs(local.z)<h.z+.18f)return true;
            }
            return false;
        }
        public static Footprint Refuge(Plot hall)=>new Footprint(hall.At(0,2.23f),new Vector3(3,2.3f,3),hall.yaw);
        public Vector3 Spot(Facility f,int i)
        {
            if(f.kind==Kind.Lobby)
            {
                if(Get(f.slots[0])==null&&Get(f.slots[1]) is Plot part)
                {
                    var hall=Get(f.owner);
                    float side=Mathf.Sign(hall.Local(part.position).x);
                    return part.position-hall.Rotation*Vector3.right*(side*2.5f);
                }
                return f.origin+Vector3.up*.14f;
            }
            if(f.kind==Kind.Room)return i==0?f.At(-1.05f,.43f)+Vector3.up*.14f:f.At(-1.96f,-1.07f)+Vector3.up*1.48f;
            var table=Get(f.slots[0]);
            var center=table?.position??f.origin;
            if(i==3)return center+Vector3.up*rules.Get(table?.kind??rules.table.example).size.y;
            if(i==0)return center;
            var q=center+Quaternion.Euler(0,f.yaw,0)*Vector3.right*((i==1?-1:1)*rules.seatDistance);
            q.y=terrain(q);return q;
        }
        public float Rotation(Facility f,int i)=>f.yaw+(f.kind==Kind.Room?(i==0?-90:90):i==1?90:i==2?-90:0);
        public ItemRequirement Rule(Facility f,int i)=>f.kind==Kind.Lobby?rules.reception:
            f.kind==Kind.Room?(i==0?rules.bed:rules.lamp):i==0?rules.table:i==3?rules.candle:rules.seat;
        public Kind Example(Facility f,int i)
        {
            if(f.kind==Kind.Lobby&&Get(f.slots[0])==null&&Get(f.slots[1]) is Plot part)
                return part.kind==Kind.Counter2?Kind.Counter3:Kind.Counter2;
            if(f.kind==Kind.Dinner&&(i==1||i==2))
                return Get(f.slots[0])?.kind switch{Kind.LowTable=>Kind.Cushion,Kind.TallTable=>Kind.Stool,_=>Kind.Dining};
            return Rule(f,i).example;
        }
        bool Fits(Facility f,int i,Plot p)
        {
            if(p==null||assigned.ContainsKey(p.id)||!Rule(f,i).Matches(rules.Get(p.kind)))return false;
            if(f.kind==Kind.Room)return p.parentId==f.owner&&Vector3.Distance(Spot(f,i),p.position)<1.15f;
            var spot=Spot(f,i);
            if(Vector3.Distance(spot,p.position)>(i==3?.16f:rules.tolerance))return false;
            if(i==1||i==2)
            {
                var table=Get(f.slots[0]);
                float drop=rules.Get(table?.kind??rules.table.example).size.y-rules.Get(p.kind).size.y;
                return Mathf.Abs(Mathf.DeltaAngle(p.yaw,Rotation(f,i)))<25&&drop>=rules.minDrop&&drop<=rules.maxDrop;
            }
            return i!=3||Get(f.slots[0])!=null&&p.parentId==f.slots[0];
        }
        void ReceptionMatch(Facility f)
        {
            var hall=Get(f.owner);
            bool Aligned(Plot p)
            {
                if(p.parentId!=f.owner||!IsFurniture(p))return false;
                float d=Mathf.Abs(Mathf.DeltaAngle(hall.yaw,p.yaw));
                var local=hall.Local(p.position);
                // The back of the hall is usable all the way to the wall. Keep the front refuge clear.
                float skew=Mathf.Min(d,180-d)*Mathf.Deg2Rad;
                var half=Extent(p);
                float width=half.x*Mathf.Cos(skew)+half.z*Mathf.Sin(skew);
                float depth=half.z*Mathf.Cos(skew)+half.x*Mathf.Sin(skew);
                return skew<=15*Mathf.Deg2Rad&&Mathf.Abs(local.x)+width<=4.01f&&
                    local.z-depth>=-4.01f&&local.z+depth<=.731f;
            }
            bool Whole(Plot p)=>p!=null&&Aligned(p)&&rules.reception.Matches(rules.Get(p.kind));
            var desk=Get(f.slots[0]);
            if(!Whole(desk))desk=island.plots.Find(Whole);
            Plot second=null;
            if(desk==null)
            {
                foreach(var a in island.plots)
                {
                    if(a.kind!=Kind.Counter2||!Aligned(a))continue;
                    var left=hall.Local(a.position);
                    second=island.plots.Find(b=>{
                        if(b.kind!=Kind.Counter3||!Aligned(b))return false;
                        var right=hall.Local(b.position);
                        return Mathf.Abs(Mathf.Abs(left.x-right.x)-2.5f)<.08f&&Mathf.Abs(left.z-right.z)<.08f
                            &&Mathf.Abs(left.x*.4f+right.x*.6f)<=1.51f;
                    });
                    if(second!=null){desk=a;break;}
                }
                // A surviving section determines the missing piece, without activating reception.
                if(desk==null)second=island.plots.Find(p=>
                    (p.kind==Kind.Counter2||p.kind==Kind.Counter3)&&Aligned(p)&&
                    Mathf.Abs(Mathf.Abs(hall.Local(p.position).x)-(p.kind==Kind.Counter2?1.5f:1))<.65f);
            }
            f.slots[0]=desk?.id;f.slots[1]=second?.id;
            if(desk!=null)assigned[desk.id]=f;
            if(second!=null)assigned[second.id]=f;
        }
        void Bind(Facility f,int i,bool existing)
        {
            var p=Get(f.slots[i]);
            if(p!=null&&Owner(p)==f)return;
            if(!Fits(f,i,p))p=existing?null:island.plots.Find(x=>IsFurniture(x)&&Fits(f,i,x));
            f.slots[i]=p?.id;
            if(p!=null)assigned.Add(p.id,f);
        }
        void Resolve()
        {
            Revision++;
            assigned.Clear();
            bool Expired(Facility f)=>!island.bookings.Exists(b=>b.id==f.owner&&b.request);
            store.plans.RemoveAll(Expired);
            store.dinners.RemoveAll(Expired);
            foreach(var f in store.buildings)
            {
                if(f.service)continue;
                if(f.kind==Kind.Lobby)ReceptionMatch(f);
                if(f.kind==Kind.Room)for(int i=0;i<2;i++)Bind(f,i,false);
                f.established|=Complete(f);
            }
            for(int i=0;i<4;i++)
                for(int pass=0;pass<2;pass++)
                {
                    foreach(var f in store.dinners)Bind(f,i,pass==0);
                    foreach(var f in store.plans)Bind(f,i,pass==0);
                }
            // Only incomplete layouts own ghosts. A broken setting becomes repairable again.
            for(int i=store.dinners.Count-1;i>=0;i--)
            {
                var f=store.dinners[i];
                if(Complete(f))continue;
                store.dinners.RemoveAt(i);store.plans.Add(f);
            }
            for(int i=store.plans.Count-1;i>=0;i--)
            {
                var f=store.plans[i];
                if(!Complete(f))continue;
                store.plans.RemoveAt(i);store.dinners.Add(f);
            }
            foreach(var b in island.bookings)
                if(b.phase!=Stay.Empty&&b.phase!=Stay.Leaving&&Get(b.roomId)==null)
                {b.room=-1;b.roomId=null;}
            foreach(var p in island.plots)if(p.kind==Kind.Candle&&p.model)
                p.model.transform.GetChild(0).GetChild(2).gameObject.SetActive(!p.wet||Interaction(p)==Kind.Dinner);
            if(island.opening?.Status==OpeningQuest.Stage.Ready)island.opening.Inspect(this);
            Changed?.Invoke();
        }
    }
}
