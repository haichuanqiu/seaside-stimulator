using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    public enum Kind { Home, Pier, Lobby, Room, Shade, Chair, Flower, Shell, Palm, Counter, Marble, Table, Dining, Rattan, Stool, Candle, Dinner, Bed, BlueBed, Lantern, Counter2, Counter3, LowTable, TallTable, Cushion, LoungeSofa, LoungeRecliner, LoungeTable, DeskChair, DeskScreen, Boardwalk }
    [Serializable] public class Design
    {
        public string label;
        public int cost, width, depth;
        public float scale;
        public Texture2D icon;
        public GameObject model;
    }
    [Serializable] public class Plot
    {
        public string id;
        public Kind kind;
        public string parentId;
        public float yaw;
        public int growth,conch;
        public Quaternion Rotation=>Quaternion.Euler(0,yaw,0);
        public Vector3 At(float x,float z)=>position+Rotation*new Vector3(x,0,z);
        public Vector3 Local(Vector3 point)=>Quaternion.Inverse(Rotation)*(point-position);
        public bool Structure=>kind<=Kind.Room||kind==Kind.Boardwalk;
        public bool wet, harvested;
        public Vector3 position;
        [NonSerialized] public bool service;
        [NonSerialized] public GameObject model;
        [NonSerialized] public Cabin cabin;
        [NonSerialized] public bool seated;
        public bool Plant => kind==Kind.Flower || kind==Kind.Palm;
        public bool Mature => growth >= 4;
        public bool Watered(bool rain) => rain || wet;
    }
    public enum Stay { Empty, Sailing, Arriving, InRoom, Invited, Relaxing, Finished, Leaving }

    [Serializable] public class Booking
    {
        public int room, arrival, departure, leg;
        public string id,roomId;
        public float diningSeconds;
        public string usingId, invitedSeat;
        public bool waitHere;
        public bool waiting, sleeping, leisure;
        [NonSerialized] public bool transfer;
        public string name;
        public Vector3 position;
        public Stay phase;
        public bool request;
        public Vector3 seaStart;
        public bool BeforeBoat(Island d)=>phase==Stay.Sailing&&(d.day<arrival||d.day==arrival&&d.hour<13.75f);
    }

    [Serializable] public class DinnerReward
    {
        public string id,name;
        public bool confirmed;
    }

    [Serializable] public class Island
    {
        [NonSerialized] internal Facilities facilities;
        internal Island SaveState()
        {
            var copy=(Island)MemberwiseClone();
            copy.plots=plots.FindAll(p=>!p.service);
            return copy;
        }
        public int facilityVersion;
        public ReefGarden reef=new();
        public Hotbar hotbar=new();
        public int day=1, money=6500, coconuts=3, seeds=5, shells, fish, weather, visits;
        public float hour=8;
        public bool foundShell, firstCatch, firstBloom;
        public bool familyRead, shellErrand, familyAlbum, firstCheckIn;
        public List<Plot> plots = new();
        public Vector3 playerPosition;
        public List<Booking> bookings=new();
        public int nextGuest;
        public Booking Occupant(int room)=>bookings.Find(b=>b.roomId==facilities.RoomAt(room)?.id&&b.phase!=Stay.Empty);
        public int FreeRoom()
        {
            int count=plots.FindAll(p=>p.kind==Kind.Room).Count;
            for(int i=0;i<count;i++)if(Occupant(i)==null&&facilities.RoomReady(facilities.RoomAt(i)))return i;
            return -1;
        }
        // Escort is a live player interaction; never lock input after loading a save.
        [NonSerialized] public Booking escort;
        public Booking Follower=>escort is {phase:Stay.InRoom,request:true} && bookings.Contains(escort)?escort:null;
        public Booking Current=>Follower??bookings.Find(b=>b.phase==Stay.InRoom&&b.request)
            ??bookings.Find(b=>b.phase==Stay.InRoom)??bookings.Find(b=>b.phase!=Stay.Empty);
        public Stay stay=>Current?.phase??Stay.Empty;
        public bool request=>Current?.request??false;
        public Plot Find(Kind kind) => plots.Find(p=>p.kind==kind);
        public string trackedQuest;
        public OpeningQuest opening=new();
        public int level=1;
        public int Level=>Math.Max(1,level);
        public string islandId;
        public int echoes,conches,unplaced;
        [NonSerialized] public int assignedConches;
        [NonSerialized] public OceanJournal journal;
        public int Conches=>conches+assignedConches;
        public int OnBeach
        {
            get
            {
                int total=0;
                foreach(var p in plots)total+=p.conch;
                return total;
            }
        }
        public bool CanReceiveGuests=>Level>=2&&facilities.Available;
        public int Sale => shells*90+fish*160;
        public void AdvanceDay(int nextWeather)
        {
            unplaced+=echoes;
            echoes=0;
            foreach(var p in plots)
            {
                if(!p.Plant) continue;
                p.harvested=false;
                if(p.Mature) continue;
                p.growth=Math.Min(4,p.growth+(p.Watered(weather==2)?2:1));
                p.wet=false;
                if(p.Mature) firstBloom=true;
            }
            day++;
            weather=nextWeather;
        }
        public List<DinnerReward> dinnerRewards=new();
        public bool ClaimDinner(string id)
        {
            if(dinnerRewards.RemoveAll(r=>r.id==id&&r.confirmed)==0)return false;
            money+=1200;
            return true;
        }
        public void Gather(bool shell)
        {
            if(shell)
            {
                shells++;
                foundShell=true;
            }
            else
            {
                fish++;
                firstCatch=true;
            }
        }
        public void FinishRequest(Booking b)
        {
            if(b.phase!=Stay.Relaxing)return;
            b.phase=Stay.Finished;b.usingId=b.invitedSeat=null;
            b.request=false;
            dinnerRewards.Add(new DinnerReward{id=b.id,name=b.name});
            if(trackedQuest==b.id)trackedQuest=null;
            facilities.Release(b);
        }
    }
}
