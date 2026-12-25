using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PearlResort
{
    [Serializable] internal sealed class Facility
    {
        [NonSerialized] public bool service;
        public string id,owner;
        public Kind kind;
        public Vector3 origin;
        public float yaw;
        public bool established;
        public string[] slots=new string[4];
        public Vector3 At(float x,float z)=>origin+Quaternion.Euler(0,yaw,0)*new Vector3(x,0,z);
    }
    [Serializable] internal sealed class FacilityStore
    {
        public string islandId;
        public List<Facility> buildings=new();
        public List<Facility> plans=new();
        public List<Facility> dinners=new();
        public List<Demonstration> routes=new();
        [Serializable] sealed class Transaction {public string island,facilities,journal;}
        // One-off reader for the old quarter-turn angles. Never reconstruct positions from grid indices.
        [Serializable] sealed class OldPose {public int turn=0;}
        [Serializable] sealed class OldReef {public OldPose[] sites=null,stored=null;}
        [Serializable] sealed class OldSlot {public OldPose[] plots=null;public OldReef reef=null;}
        public static Island ReadIsland(string path)
        {
            var json=File.ReadAllText(path);
            var data=JsonUtility.FromJson<Island>(json);
            data.bookings??=new();
            data.opening??=new();
            data.reef??=new();
            if(data.facilityVersion>=2)return data;
            var old=JsonUtility.FromJson<OldSlot>(json);
            if(old.plots!=null)
                for(int i=0;i<old.plots.Length;i++)data.plots[i].yaw=90*old.plots[i].turn;
            if(old.reef?.sites!=null)
                for(int i=0;i<old.reef.sites.Length;i++)data.reef.sites[i].yaw=90*old.reef.sites[i].turn;
            if(old.reef?.stored!=null)
                for(int i=0;i<old.reef.stored.Length;i++)data.reef.stored[i].yaw=90*old.reef.stored[i].turn;
            if(data.opening.Completed)data.level=2;
            return data;
        }
        static string Side(string path)=>Path.ChangeExtension(path,"facilities.json");
        static void Write(string path,string text)
        {
            File.WriteAllText(path+".tmp",text);
            if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");
            else File.Move(path+".tmp",path);
        }
        public static void Recover(string path)
        {
            if(!File.Exists(path+".pending"))return;
            var t=JsonUtility.FromJson<Transaction>(File.ReadAllText(path+".pending"));
            if(!string.IsNullOrEmpty(t.journal))Write(Path.Combine(Path.GetDirectoryName(path),"ocean-journal.json"),t.journal);
            Write(Side(path),t.facilities);
            Write(path,t.island);
            File.Delete(path+".pending");
        }
        public void Save(string path,Island data)
        {
            Recover(path);
            var snapshot=(FacilityStore)MemberwiseClone();
            snapshot.buildings=buildings.FindAll(f=>!f.service);
            var t=new Transaction{island=JsonUtility.ToJson(data.SaveState()),facilities=JsonUtility.ToJson(snapshot),journal=data.journal?.Pending};
            Write(path+".pending",JsonUtility.ToJson(t));
            if(!string.IsNullOrEmpty(t.journal))Write(Path.Combine(Path.GetDirectoryName(path),"ocean-journal.json"),t.journal);
            Write(Side(path),t.facilities);
            Write(path,t.island);
            File.Delete(path+".pending");
            data.journal?.Saved();
        }
        public static FacilityStore Load(string path,Island data)
        {
            if(path==null||!File.Exists(Side(path)))
            {
                if(data.facilityVersion>0)throw new InvalidDataException("Missing facilities: "+path);
                return new FacilityStore{islandId=data.islandId};
            }
            var store=JsonUtility.FromJson<FacilityStore>(File.ReadAllText(Side(path)));
            if(store.islandId!=data.islandId)throw new InvalidDataException("Facility slot mismatch");
            return store;
        }
    }
}