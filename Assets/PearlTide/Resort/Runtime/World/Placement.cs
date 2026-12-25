using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    internal readonly struct PlacementChoice
    {
        public readonly Kind kind;
        public readonly Item item;
        public bool Marine=>item==Item.Rack||item==Item.Rock||item>=Item.Reef;
        public PlacementChoice(Kind k)
        {
            kind=k;
            item=k==Kind.Flower?Item.Seed:k==Kind.Palm?Item.Coconut:Item.Empty;
        }
        public PlacementChoice(Item i)
        {
            item=i;
            kind=i==Item.Seed?Kind.Flower:i==Item.Coconut?Kind.Palm:Kind.Shell;
        }
    }

    // Both cameras supply a world hit. No input, UI, or camera state in this transaction.
    internal sealed class Placement
    {
        readonly Island data;
        internal DeskWords labels;
        readonly Design[] designs;
        readonly Func<Vector3,float> Ground;
        readonly IEnumerable<Vector3> palms;
        readonly string noSeeds,noCash,blocked;
        public Placement(Island island,Design[] catalog,Func<Vector3,float> ground,IEnumerable<Vector3> trees,
            string seeds,string funds,string unavailable)
        {
            data=island;designs=catalog;Ground=ground;palms=trees;
            noSeeds=seeds;noCash=funds;blocked=unavailable;
        }
        public static int Price(Item item)=>item==Item.Rack?180:item==Item.Rock?120:0;
        public Reef Stored(Item item)
        {
            if(item<Item.Reef)return null;
            var list=data.reef.stored;
            for(int i=list.Count-1;i>=0;i--)
                if(ReefStack.Key(list[i])==item)return list[i];
            return null;
        }
        public readonly struct Plan
        {
            public readonly Plot plot;
            public readonly Reef reef;
            public readonly Vector3 point;
            public readonly string reason;
            public bool Valid=>reason=="";
            public Plan(Plot p,Reef r,Vector3 at,string error)
            {plot=p;reef=r;point=at;reason=error;}
        }
        readonly Reef rack=new Reef{stage=ReefStage.Nursery};
        readonly Reef rock=new Reef{stage=ReefStage.Base};
        public bool Trace(Ray ray,float reach,MeshCollider beach,out Vector3 point,out Reef support)
        {
            bool hit=beach.Raycast(ray,out var floor,reach);
            point=floor.point;
            support=null;
            float limit=hit?floor.distance:reach;
            foreach(var site in data.reef.sites)
            {
                if(!site.Mature||site.Rack||site.plugs.Count==0)continue;
                var mesh=site.plugs[0].picking;
                if(!mesh||!mesh.Raycast(ray,out var face,limit))continue;
                support=site;point=face.point;limit=face.distance;hit=true;
            }
            return hit;
        }
        bool Shelf(Reef host,Vector3 hit,float radius,out Vector3 at)
        {
            at=hit;
            if(!data.reef.sites.Contains(host)||!host.Mature||host.Rack||host.plugs.Count==0)return false;
            var mesh=host.plugs[0].picking;
            if(!mesh)return false;
            bool Sample(Vector3 q,out RaycastHit face)=>mesh.Raycast(new Ray(q+Vector3.up*.38f,Vector3.down),out face,.76f);
            var grid=SnapEnabled?new Vector3(Mathf.Round(hit.x*2)*.5f,hit.y,Mathf.Round(hit.z*2)*.5f):hit;
            if(!Sample(grid,out var center)||center.point.y>-.12f)return false;
            at=center.point;
            int flat=0;
            for(int i=0;i<8;i++)
            {
                var offset=Quaternion.Euler(0,i*45,0)*Vector3.forward*(radius*.62f);
                if(Sample(at+offset,out var edge)&&Mathf.Abs(edge.point.y-at.y)<.23f)flat++;
            }
            return flat>=6;
        }
        public Plan Evaluate(PlacementChoice choice,Vector3 hit,float turn,Vector3 player,Reef support=null)
        {
            if(!choice.Marine)
            {
                if(choice.kind==Kind.Shell)return new Plan(null,null,hit,blocked);
                var plot=new Plot{kind=choice.kind,yaw=turn};
                Snap(plot,hit);
                var error=Check(plot,player);
                return new Plan(plot,null,plot.position,error);
            }
            var at=SnapEnabled?new Vector3(Mathf.Round(hit.x/2)*2,0,Mathf.Round(hit.z/2)*2):hit;
            at.y=Ground(at);
            var reef=Stored(choice.item);
            if(choice.item<Item.Reef)
            {
                reef=choice.item==Item.Rack?rack:rock;
                reef.cleaned=data.reef.dawn;
            }
            if(reef==null||!reef.Mature&&choice.item>=Item.Reef)return new Plan(null,null,at,blocked);
            float radius=reef.Radius;
            bool supported=support==null?Seabed(at,radius,reef.stage,SnapEnabled):
                !reef.Rack&&Shelf(support,hit,radius,out at);
            var delta=at-player;
            delta.y=Mathf.Max(0,at.y-player.y-.5f,player.y-at.y-reef.Height-.5f);
            bool clear=supported&&delta.sqrMagnitude>radius*radius&&(!SnapEnabled||data.reef.Clear(at,radius,support,reef.Height));
            return new Plan(null,reef,at,!clear?blocked:data.money<Price(choice.item)?noCash:"");
        }
        public Plan Commit(PlacementChoice choice,Vector3 hit,float turn,Vector3 player,Reef support=null)
        {
            var plan=Evaluate(choice,hit,turn,player,support);
            if(!plan.Valid)return plan;
            if(plan.plot!=null)
            {
                if(Moving!=null)
                {
                    var root=Moving;
                    var delta=plan.plot.Rotation*Quaternion.Inverse(root.Rotation);
                    foreach(var child in data.plots)
                    {
                        if(child==root||child.id==null||!ignored.Contains(child.id))continue;
                        child.position=plan.point+delta*(child.position-root.position);
                        child.yaw=Mathf.Repeat(child.yaw+plan.plot.yaw-root.yaw,360);
                    }
                    root.position=plan.point;root.yaw=plan.plot.yaw;root.parentId=plan.plot.parentId;
                    // Cabin tests read the scene transform when a change wakes a waiting guest.
                    if(root.cabin!=null&&root.model)root.model.transform.SetPositionAndRotation(root.position,root.Rotation);
                    data.facilities.Moved(root);
                    BeginMove(null);
                    return new Plan(root,null,root.position,"");
                }
                if(choice.item==Item.Seed)data.seeds--;
                if(choice.item==Item.Coconut)data.coconuts--;
                data.money-=designs[(int)choice.kind].cost;
                if(choice.kind==Kind.Dinner)data.facilities.PlacePlan(plan.plot);
                else data.plots.Add(plan.plot);
            }
            else
            {
                if(choice.item<Item.Reef)
                {
                    data.money-=Price(choice.item);
                    var created=data.reef.Add(plan.reef.stage,plan.point,data.reef.dawn);
                    created.yaw=turn;created.supportId=support?.id??0;
                    return new Plan(null,created,plan.point,"");
                }
                var r=plan.reef;
                data.reef.stored.Remove(r);
                r.yaw=Mathf.Repeat(r.yaw+turn,360);
                r.pos=plan.point;r.supportId=support?.id??0;
                data.reef.sites.Add(r);
            }
            return plan;
        }
        public bool SnapEnabled=true;
        public GridFrame Frame {get;private set;}
        public Plot Moving {get;private set;}
        readonly HashSet<string> ignored=new();
        readonly PlacementGrid occupancy=new();
        public void BeginMove(Plot p)
        {
            Moving=p;ignored.Clear();
            if(p==null)return;
            foreach(var q in data.plots)if(q==p||data.facilities.IsChild(q,p.id))ignored.Add(q.id);
        }
        internal Vector3 Half(Plot p)
        {
            if(p.kind>=Kind.Counter&&!p.Structure)return data.facilities.Extent(p);
            var d=designs[(int)p.kind];
            return new Vector3(d.width,p.Structure?2.3f:.8f,d.depth);
        }
        internal Footprint Bounds(Plot p)=>new Footprint(p.position,Half(p)*2,p.yaw);
        internal bool Contains(Plot p,Vector3 point,float extra=.02f)
        {
            var v=p.Local(point);var h=Half(p);
            return Mathf.Abs(v.x)<h.x+extra&&Mathf.Abs(v.z)<h.z+extra;
        }
        bool Protected(Plot p)
        {
            var box=Bounds(p);
            foreach(var other in data.plots)
            {
                if(other.kind==Kind.Shell||ignored.Contains(other.id))continue;
                if(other.kind==Kind.Lobby&&box.Overlaps(Facilities.Refuge(other)))return true;
                if(p.kind==Kind.Lobby&&Facilities.Refuge(p).Overlaps(Bounds(other)))return true;
            }
            return false;
        }
        string Check(Plot p,Vector3 player)
        {
            var d=designs[(int)p.kind];
            if(Moving==null)
            {
                if(p.kind==Kind.Palm&&data.coconuts<=0||p.kind==Kind.Flower&&data.seeds==0)return noSeeds;
                if(d.cost>data.money)return noCash;
                if((p.kind==Kind.Pier||p.kind==Kind.Lobby||p.kind==Kind.Home)&&data.Find(p.kind)!=null)return labels.unique+d.label;
            }
            if(p.kind==Kind.Dinner)
            {
                if(data.facilities.Pending==null)return labels.noPlan;
                if(!Beach(p.position))return labels.beachOnly;
                foreach(var f in data.facilities.store.plans)
                    if(Demonstration.Flat(f.origin,p.position)<4.5f)return blocked;
                foreach(var other in data.plots)
                    if(other.Structure&&Contains(other,p.position,2))return blocked;
                return "";
            }
            var h=Half(p);
            var host=data.facilities.Get(p.parentId);
            if(p.kind==Kind.Candle&&host==null)return labels.onTable;
            if(p.kind==Kind.Lantern&&host?.kind!=Kind.Room)return labels.wallOnly;
            if(host==null)
            {
                float lo=100,hi=-100;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                {
                    float y=Ground(p.At(x*h.x,z*h.z));
                    lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
                }
                if(p.Structure&&(lo<.08f||p.kind==Kind.Pier||p.kind==Kind.Boardwalk))
                {
                    // Continuous deck elevation. The seafloor may slope under the pilings.
                    if(p.kind==Kind.Pier&&lo>0)return labels.pierEdge;
                    // Old saves may still move a legacy pier. Depth is not a slope.
                    if((p.kind!=Kind.Pier && lo< -3)||hi>1.85f)return labels.steep;
                    if(SnapEnabled)foreach(var site in data.reef.sites)if(Contains(p,site.pos,site.Radius))return blocked;
                    p.position.y=Mathf.Max(.54f,hi);
                }
                else
                {
                    if(lo<.08f)return labels.dry;
                    if(hi-lo>1.85f)return labels.steep;
                    if(p.Structure)p.position.y=hi;
                }
            }
            if(Protected(p))return labels.safeZone;
            if(Moving!=null)
            {
                var rotation=p.Rotation*Quaternion.Inverse(Moving.Rotation);
                foreach(var child in data.plots)
                {
                    if(child==Moving||child.id==null||!ignored.Contains(child.id))continue;
                    var projected=new Plot{kind=child.kind,position=p.position+rotation*(child.position-Moving.position),
                        yaw=child.yaw+p.yaw-Moving.yaw,parentId=child.parentId};
                    if(Protected(projected))return labels.safeZone;
                    if(SnapEnabled&&occupancy.Occupied(data,Frame,projected,Bounds,ignored))return blocked;
                }
            }
            if(SnapEnabled)
            {
                if(occupancy.Occupied(data,Frame,p,Bounds,ignored))return blocked;
                foreach(var tree in palms)if(Contains(p,tree,.28f))return labels.palmBlock;
            }
            return "";
        }
        internal bool Seabed(Vector3 p,float radius,ReefStage stage=ReefStage.Loose,bool checkPier=true)
        {
            float y=Ground(p);
            float depth=stage switch
            {
                ReefStage.Giant=>5.5f,
                ReefStage.Colony or ReefStage.Base=>3.05f,
                _=>1.32f
            };
            if(y> -depth||y< -14)return false;
            if(checkPier)foreach(var plot in data.plots)
                if(plot.Structure&&Contains(plot,p,radius))return false;
            for(int i=0;i<8;i++)
            {
                float h=Ground(p+Quaternion.Euler(0,i*45,0)*Vector3.forward*radius);
                if(h>-.95f||Mathf.Abs(h-y)>Mathf.Max(.65f,radius*.35f))return false;
            }
            return true;
        }
        bool Beach(Vector3 center)
        {
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
            {
                float y=Ground(center+new Vector3(x*1.7f,0,z*1.7f));
                if(y<.08f||y>3||Mathf.Abs(y-center.y)>.38f)return false;
            }
            for(int j=0;j<12;j++)
                if(Ground(center+Quaternion.Euler(0,30*j,0)*Vector3.forward*18)<0)return true;
            return false;
        }
        internal Plot SurfaceAt(Vector3 point)
        {
            foreach(var q in data.plots)
                if(q.Structure&&!ignored.Contains(q.id)&&Contains(q,point))return q;
            return null;
        }
        void Snap(Plot p,Vector3 at)
        {
            var world=data.facilities;
            var host=world.IsFurniture(p)?SurfaceAt(at):null;
            Frame=new GridFrame(host);
            p.parentId=host?.id;
            p.position=SnapEnabled?Frame.Snap(at):at;
            p.position.y=host!=null?host.position.y+.14f:Ground(p.position);
            p.yaw=Mathf.Repeat(SnapEnabled?Frame.yaw+90*Mathf.Round(p.yaw/90):p.yaw,360);
            if(p.kind==Kind.Candle||p.kind==Kind.Dinner)
            {
                var table=data.plots.Find(t=>world.rules.table.Matches(world.rules.Get(t.kind))&&Demonstration.Flat(t.position,at)<.8f);
                if(table!=null)
                {
                    if(p.kind==Kind.Candle)
                    {
                        p.parentId=table.id;
                        p.position=table.position+Vector3.up*world.rules.Get(table.kind).size.y;
                    }
                    else {p.position=table.position;p.yaw=table.yaw;}
                    return;
                }
                if(p.kind==Kind.Candle)p.parentId=null;
            }
            if(host?.kind==Kind.Room&&p.kind==Kind.Lantern)
            {
                var local=host.Local(at);
                p.position=host.At(-1.96f,Mathf.Clamp(local.z,-1.55f,1.55f))+Vector3.up*1.48f;
                p.yaw=host.yaw+90;return;
            }
            if(!SnapEnabled||!world.IsFurniture(p))return;
            if(host?.kind==Kind.Lobby)
            {
                if(p.kind==Kind.Counter2||p.kind==Kind.Counter3)
                {
                    var hall=world.Building(host);
                    p.position=world.Example(hall,0)==p.kind?world.Spot(hall,0):
                        host.At(p.kind==Kind.Counter2?-1.5f:1,0)+Vector3.up*.14f;
                    p.yaw=host.yaw;return;
                }
            }
            if(host!=null&&world.Building(host) is Facility building&&Magnet(building,p,at))return;
            foreach(var plan in world.store.plans)if(Magnet(plan,p,at))return;
        }
        bool Magnet(Facility f,Plot p,Vector3 at)
        {
            var world=data.facilities;
            for(int i=0;i<Facilities.Count(f);i++)
            {
                if(world.Get(f.slots[i])!=null||!world.Rule(f,i).Matches(world.rules.Get(p.kind)))continue;
                if(Demonstration.Flat(world.Spot(f,i),at)>(f.kind==Kind.Lobby?2.3f:1f))continue;
                p.position=world.Spot(f,i);p.yaw=world.Rotation(f,i);
                return true;
            }
            return false;
        }
    }
}
