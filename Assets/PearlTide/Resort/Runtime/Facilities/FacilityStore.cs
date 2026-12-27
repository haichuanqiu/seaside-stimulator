using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PearlResort
{
    [Serializable] internal sealed class FacilityStore
    {
        public string islandId;
        // Only crops and shoreline pickups live here. Buildings come from scene components.
        [SerializeField] int decorVersion;
        [SerializeField] List<Plot> decor;

        public List<Demonstration> routes=new();
        [Serializable] sealed class Transaction {public string island,facilities,journal;}
        public static Island ReadIsland(string path)
        {
            var data=JsonUtility.FromJson<Island>(File.ReadAllText(path));
            if(data==null || data.facilityVersion!=Island.FacilityVersion || string.IsNullOrEmpty(data.islandId) ||
                data.bookings==null || data.bookings.Exists(b=>b==null || string.IsNullOrEmpty(b.id)) ||
                data.opening==null || data.reef?.stored==null || data.reef.sites==null || data.season==null ||
                data.hotbar?.slots?.Length!=Hotbar.Size || data.hotbar.pack?.Length!=Hotbar.PageSize*Hotbar.Pages)
                throw new InvalidDataException("岛屿存档格式无效，已保留原文件。");
            data.season.Validate();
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
            snapshot.decorVersion = 1;
            snapshot.decor = data.plots.FindAll(p => !p.service && (p.Plant || p.kind==Kind.Shell));
            var t=new Transaction{island=JsonUtility.ToJson(data),facilities=JsonUtility.ToJson(snapshot),journal=data.journal?.Pending};
            Write(path+".pending",JsonUtility.ToJson(t));
            if(!string.IsNullOrEmpty(t.journal))Write(Path.Combine(Path.GetDirectoryName(path),"ocean-journal.json"),t.journal);
            Write(Side(path),t.facilities);
            Write(path,t.island);
            File.Delete(path+".pending");
            data.journal?.Saved();
        }
        public static FacilityStore Load(string path,Island data)
        {
            var store=JsonUtility.FromJson<FacilityStore>(File.ReadAllText(Side(path)));
            if(store==null || store.islandId!=data.islandId)throw new InvalidDataException("Facility slot mismatch");
            if(store.decorVersion!=1 || store.decor==null || store.decor.Exists(p=>p==null || (!p.Plant && p.kind!=Kind.Shell)))
                throw new InvalidDataException("设施存档格式无效，已保留原文件。");
            data.plots=store.decor;
            store.decor=null;
            return store;
        }
    }
}