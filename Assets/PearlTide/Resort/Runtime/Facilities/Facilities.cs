using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    internal sealed class Facilities : IGuestTerrain
    {
        float IGuestTerrain.HeightAt(Vector3 point) => terrain(point);
        bool IGuestTerrain.AllowsTransfer => Host(Kind.Pier)?.service == true;
        bool IGuestTerrain.TryLobbyPoint(float x, float z, out Vector3 position)
        {
            var lobby = Host(Kind.Lobby);
            position = lobby?.At(x,z) ?? default;
            return lobby != null;
        }

        readonly Island island;
        public readonly FacilityStore store;
        readonly Dictionary<string,Plot> objects=new();
        public readonly FacilityRoutes paths;
        public readonly Func<Vector3,float> terrain;
        public event Action Changed;
        public int Revision {get;private set;}
        public readonly ActorRecovery recovery;
        public Facilities(Island data,FacilityStore save,Func<Vector3,float> floor,PearlTide.Presentation.ShoreService[] services=null)
        {
            island=data;store=save;terrain=floor;
            paths=new FacilityRoutes(this,save.routes);
            recovery=new ActorRecovery(this,data.bookings);
            foreach(var p in data.plots)Register(p);
            ImportServices(services);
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
                if(kind==Kind.Pier)continue;
                var use=new Plot{kind=kind==Kind.Lobby?Kind.Counter:Kind.Bed,id=p.id+"/use",
                    position=point.destination,yaw=p.yaw,service=true,parentId=p.id};
                Register(use);
            }
        }
        internal void RefreshServices(PearlTide.Presentation.ShoreService[] services)
        {
            foreach(var p in island.plots)
                if(p.service){objects.Remove(p.id);objects.Remove(p.id+"/use");}
            island.plots.RemoveAll(p=>p.service);
            ImportServices(services);
            Resolve();
        }
        public static string Id()=>Guid.NewGuid().ToString("N");
        void Register(Plot p)
        {
            if(p.kind==Kind.Shell)return;
            if(string.IsNullOrEmpty(p.id))p.id=Id();
            objects.Add(p.id,p);
        }
        public void Placed(Plot p)
        {
            Register(p);
            Resolve();
        }
        public void Removed(List<Plot> items)
        {
            foreach(var p in items)
            {
                objects.Remove(p.id);
                store.routes.RemoveAll(r=>Array.IndexOf(r.key.Split('/'),p.id)>=0);
            }
            Resolve();
        }
        public void Release(Booking b)
        {
            paths.Forget(b);
            Resolve();
        }
        public Plot Get(string id)=>!string.IsNullOrEmpty(id)&&objects.TryGetValue(id,out var p)?p:null;
        public Plot RoomAt(int n)
        {
            foreach(var p in island.plots)if(p.kind==Kind.Room&&n--==0)return p;
            return null;
        }
        // Room, desk and pier positions are transient samples of scene service points.
        public Plot Host(Kind kind)=>island.plots.Find(p=>p.service && p.kind==kind);
        public Vector3 Reception=>Get(Host(Kind.Lobby)?.id+"/use").position;
        public Plot Bed(Booking guest)=>Get(guest.roomId+"/use");
        public bool RoomReady(Plot p)=>p!=null && p.kind==Kind.Room && Get(p.id+"/use")!=null;
        public bool Ready(Kind kind)=>kind==Kind.Room?island.plots.Exists(RoomReady):Host(kind)!=null;
        public bool Available=>Ready(Kind.Pier)&&Ready(Kind.Lobby)&&Ready(Kind.Room);

        public bool Blocks(Vector3 at)
        {
            foreach(var p in objects.Values)
                if(!p.service && p.kind==Kind.Palm && IslandPlay.Distance(at,p.position)<.48f)return true;
            return false;
        }

        void Resolve()
        {
            Revision++;
            foreach(var b in island.bookings)
                if(b.phase!=Stay.Empty && b.phase!=Stay.Leaving && Get(b.roomId)==null)b.roomId=null;
            island.opening?.Inspect(Ready);
            Changed?.Invoke();
        }
    }
}
