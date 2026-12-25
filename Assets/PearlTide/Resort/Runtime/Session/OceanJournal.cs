using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PearlResort
{
    // Each stored entry is a notebook outcome. Only the first outcome of an input recipe pays.
    [Serializable] public sealed class OceanJournal
    {
        public List<int> discoveries=new();
        public List<string> assigned=new();
        [NonSerialized] HashSet<int> recipes;
        [NonSerialized] string path;
        [NonSerialized] bool dirty;
        public int Available=>Math.Max(0,recipes.Count-assigned.Count);

        public static OceanJournal Connect(Island island,string slot,Action reward)
        {
            string file=slot==null?null:Path.Combine(Path.GetDirectoryName(slot),"ocean-journal.json");
            var book=file!=null&&File.Exists(file)?JsonUtility.FromJson<OceanJournal>(File.ReadAllText(file)):new OceanJournal();
            book.path=file;
            book.recipes=new HashSet<int>();
            foreach(int id in book.discoveries)book.recipes.Add(id/16);
            if(island.reef.discoveries!=null)
                foreach(int id in island.reef.discoveries)
                    if(!book.discoveries.Contains(id))
                    {
                        book.discoveries.Add(id);
                        book.recipes.Add(id/16);
                        book.dirty=true;
                    }
            island.reef.discoveries=book.discoveries;
            island.reef.onDiscovery=id=>{
                book.dirty=true;
                if(book.recipes.Add(id/16))reward?.Invoke();
            };
            island.journal=book;
            island.assignedConches=book.assigned.FindAll(x=>x==island.islandId).Count;
            return book;
        }

        internal bool Assign(Island island,int need)
        {
            if(island.journal!=this||need<=0||need>Available)return false;
            for(int i=0;i<need;i++)assigned.Add(island.islandId);
            island.assignedConches+=need;
            dirty=true;
            return true;
        }

        internal string Pending=>path!=null&&dirty?JsonUtility.ToJson(this):null;
        internal void Saved()=>dirty=false;
    }
}
