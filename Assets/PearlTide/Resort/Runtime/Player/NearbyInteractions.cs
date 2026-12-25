using System.Collections.Generic;
using UnityEngine;
using PearlTide.Presentation;

namespace PearlResort
{
    // The list shown last frame is also the list F acts on. Never substitute another
    // target if the displayed guest walks away or a pickup disappears before the press.
    internal sealed class NearbyInteractions
    {
        internal readonly struct Option
        {
            public readonly Collectible pickup;
            public readonly Plot plot;
            public readonly Booking guest;
            public readonly float distance;
            public readonly WalkSeat seat;
            public readonly WalkSlide slide;
            public object Target => (object)slide ?? (object)seat ?? (object)pickup ?? (object)plot ?? guest;

            public Option(float distance, Collectible pickup = null, Plot plot = null, Booking guest = null,WalkSeat seat=null,WalkSlide slide=null)
            {
                this.slide=slide;
                this.seat=seat;
                this.distance = distance;
                this.pickup = pickup;
                this.plot = plot;
                this.guest = guest;
            }
        }

        readonly List<Option> options = new();
        readonly List<WalkSeat> seats=new();
        readonly Island island;
        readonly PickupRange sensor;
        object pinned;
        public int Index { get; private set; }
        public int Count => options.Count;
        public Option this[int index] => options[index];

        public NearbyInteractions(Island island, PickupRange sensor)
        {
            this.island = island;
            this.sensor = sensor;
        }

        public void Scroll(float delta)
        {
            if (Count < 2 || delta == 0) return;
            Index = (Index + (delta > 0 ? -1 : 1) + Count) % Count;
            pinned = options[Index].Target;
        }

        bool Available(Option option, Vector3 feet, bool swimming, bool submerged)
        {
            if(island.Follower is Booking following)
            {
                if(option.guest==following)return (following.position-feet).sqrMagnitude<=2.6f*2.6f;
                return !swimming && option.plot!=null && (option.plot.position-feet).sqrMagnitude<=2.6f*2.6f &&
                    island.facilities.InvitationSeat(following,option.plot)!=null;
            }
            if(!ReferenceEquals(option.slide,null))
                return !swimming && option.slide && option.slide.CanBoard(sensor,feet,false);
            if(!ReferenceEquals(option.seat,null))
                return !swimming && option.seat && option.seat.CanSit(sensor,feet) && Visible(option.seat,feet);
            var item = option.pickup;
            if (item)
                return item.isActiveAndEnabled && (item.transform.position - sensor.transform.position).sqrMagnitude < 7.4f &&
                    (item.reef != null ? submerged && island.reef.sites.Contains(item.reef)
                                      : !swimming && island.plots.Contains(item.shell));
            if (swimming) return false;
            var guest = option.guest;
            if (guest != null)
                return guest.phase >= Stay.Arriving && !guest.sleeping &&
                    (guest.position - feet).sqrMagnitude <= 2.6f * 2.6f;
            var plot = option.plot;
            if (plot == null) return false;
            if(plot.kind==Kind.Bed && plot.service)
            {
                if(island.facilities.Get(plot.id)!=plot || (plot.position-feet).sqrMagnitude>2.6f*2.6f)return false;
                foreach(var booking in island.bookings)
                    if(booking.phase!=Stay.Empty && booking.roomId==plot.parentId)return false;
                return true;
            }
            if (plot.kind == Kind.Home) return plot.service
                ? island.plots.Contains(plot) && (plot.position-feet).sqrMagnitude<=2.6f*2.6f
                : plot.cabin != null && plot.cabin.AtBed(feet);
            return plot.Plant && plot.Mature && !plot.harvested && (plot.position - feet).sqrMagnitude <= 2.6f * 2.6f;
        }

        public bool TrySelect(Vector3 feet, bool swimming, bool submerged, out Option option, object target=null)
        {
            int index=Index;
            if(target!=null)
            {
                index=0;
                while(index<Count && !ReferenceEquals(options[index].Target,target)) index++;
            }
            option = index>=Count ? default : options[index];
            if(index>=Count)return false;
            if (!Available(option, feet, swimming, submerged)) return false;
            if (option.guest != null) return island.bookings.Contains(option.guest);
            // Service beds live in the facility registry. Available checked identity and occupancy.
            if (option.plot is { service:true, kind:Kind.Bed }) return true;
            return option.plot == null || island.plots.Contains(option.plot);
        }

        bool Visible(WalkSeat seat,Vector3 feet)
        {
            var origin=feet+Vector3.up*1.27f;
            var point=seat.UsePosition+Vector3.up*.32f;
            if(!Physics.Linecast(origin,point,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return true;
            var root=seat is CurveSeat?seat.transform.parent:seat.transform;
            return hit.transform.IsChildOf(root) || hit.transform==sensor.transform.parent;
        }

        public WalkSlide Entrance {get;private set;}
        public void Refresh(Vector3 feet, bool swimming, bool submerged, bool enabled,WalkSeat occupied,Camera eye,bool allowSlide)
        {
            Entrance=null;
            options.Clear();
            Index = 0;
            if (!enabled) { pinned = null; return; }
            if(occupied)
            {
                pinned=null;
                options.Add(new Option(0,seat:occupied));
                return;
            }
            if(island.Follower is Booking guestToLead)
            {
                var plan=island.facilities.Plan(guestToLead);
                Option? closest=null;
                if(!swimming && island.facilities.Complete(plan))
                {
                    for(int i=0;i<3;i++)
                    {
                        var item=island.facilities.Get(plan.slots[i]);
                        var choice=new Option((item.position-feet).sqrMagnitude,plot:item);
                        if(Available(choice,feet,false,false) && (!closest.HasValue || choice.distance<closest.Value.distance))
                            closest=choice;
                    }
                }
                if(closest.HasValue)options.Add(closest.Value);
                var talk=new Option((guestToLead.position-feet).sqrMagnitude,guest:guestToLead);
                if(Available(talk,feet,swimming,submerged))options.Add(talk);
                Index=options.FindIndex(x=>ReferenceEquals(x.Target,pinned));
                if(Index<0){Index=0;pinned=null;}
                return;
            }
            sensor.nearby.RemoveAll(item => !item);
            foreach (var item in sensor.nearby)
            {
                var option = new Option((item.transform.position - sensor.transform.position).sqrMagnitude, pickup: item);
                if (Available(option, feet, swimming, submerged)) options.Add(option);
            }
            if (!swimming)
            {
                if(allowSlide)Entrance=WalkSlide.NearbyEntrance(sensor,feet);
                if(Entrance)options.Add(new Option(0,slide:Entrance));
                WalkSeat.NearbySeats(sensor,feet,seats);
                foreach(var seat in seats)
                {
                    if(!Visible(seat,feet))continue;
                    var direction=seat.UsePosition-eye.transform.position;
                    float offAxis=Vector3.Cross(eye.transform.forward,direction).sqrMagnitude;
                    float score=(seat.UsePosition-feet).sqrMagnitude+offAxis;
                    options.Add(new Option(score,seat:seat));
                }
                foreach (var plot in island.plots)
                {
                    if(plot.service && plot.kind==Kind.Room)
                    {
                        var bed=island.facilities.Get(plot.id+"/use");
                        if(bed==null)continue;
                        var rest=new Option((bed.position-feet).sqrMagnitude,plot:bed);
                        if(Available(rest,feet,false,false))options.Add(rest);
                        continue;
                    }
                    if (plot.kind != Kind.Home && !plot.Plant) continue;
                    var option = new Option((plot.position - feet).sqrMagnitude, plot: plot);
                    if (Available(option, feet, false, false)) options.Add(option);
                }
                foreach (var guest in island.bookings)
                {
                    var option = new Option((guest.position - feet).sqrMagnitude, guest: guest);
                    if (Available(option, feet, false, false)) options.Add(option);
                }
            }
            // Keep loose items together for consecutive pickups. Preserve an explicit
            // wheel selection by identity, even when a moving visitor changes rank.
            if (Count > 1) options.Sort(Compare);
            if (pinned == null) return;
            for (int i = 0; i < Count; i++)
                if (ReferenceEquals(options[i].Target, pinned)) { Index = i; return; }
            pinned = null;
        }

        static int Compare(Option a, Option b)
        {
            if ((a.pickup != null) != (b.pickup != null)) return a.pickup != null ? -1 : 1;
            return a.distance.CompareTo(b.distance);
        }
    }
}
