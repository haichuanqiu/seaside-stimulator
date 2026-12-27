using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    [Serializable] public class Design
    {
        public string label;
        public int cost, width, depth;
        public float scale;
        public Texture2D icon;
        public GameObject model;
    }
    [Serializable] public class Plot : ICrop
    {
        Kind ICrop.Kind => kind;
        int ICrop.Growth { get => growth; set => growth = value; }
        bool ICrop.Wet { get => wet; set => wet = value; }
        bool ICrop.Harvested { get => harvested; set => harvested = value; }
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
        [NonSerialized] public bool service, authored;
        [NonSerialized] public GameObject model;
        [NonSerialized] public bool seated;
        public bool Plant => kind==Kind.Flower || kind==Kind.Palm;
        public bool Mature => growth >= 4;
        public bool Watered(bool rain) => rain || wet;
    }
    [Serializable] public class Island
    {
        [NonSerialized] internal Facilities facilities;
        public const int FacilityVersion=2;
        public int facilityVersion=FacilityVersion;
        public ReefGarden reef=new();
        public Hotbar hotbar=new();
        public int day=1, money=6500, coconuts=3, seeds=5, shells, fish, weather, visits;
        public float hour=8;
        public bool foundShell, firstCatch, firstBloom;
        public bool familyRead, shellErrand, familyAlbum, firstCheckIn;
        [NonSerialized] public List<Plot> plots = new();
        public Vector3 playerPosition;
        public List<Booking> bookings=new();
        public GuestChat messages=new();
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
        public Booking TrackedGuest => string.IsNullOrEmpty(trackedQuest) ? null :
            bookings.Find(b=>b.id==trackedQuest && b.phase>Stay.Empty && b.phase<Stay.Finished);
        public Booking Current=>Follower??TrackedGuest??bookings.Find(b=>b.phase==Stay.InRoom&&b.request)
            ??bookings.Find(b=>b.phase==Stay.InRoom)??bookings.Find(b=>b.phase!=Stay.Empty);
        public Stay stay=>Current?.phase??Stay.Empty;
        public bool request=>Current?.request??false;
        public Plot Find(Kind kind) => plots.Find(p=>p.kind==kind);
        public string trackedQuest;
        public OpeningQuest opening=new();
        public int level=1;
        [NonSerialized] GuestIdeas ideas;
        internal GuestIdeas Ideas => ideas ??= new GuestIdeas(this);
        public IslandSeason season = new();
        [NonSerialized] public bool creative;
        public int Level=>creative ? 8 : Math.Max(1,level);
        public bool CanAfford(int cost)=>creative || money>=cost;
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
        public int Sale => ResortPayments.CatchValue(this);
        public void AdvanceDay(int nextWeather)
        {
            unplaced+=echoes;
            echoes=0;
            foreach(var p in plots)
            {
                if(GardenPlant.NewDay(p,weather==2))firstBloom=true;
            }
            day++;
            weather=nextWeather;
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

    }
}
