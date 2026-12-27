using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation.BuildingGeometry
{
    // Main thread only. A displayed mesh belongs to the renderer, never to the eviction list.
    internal static class FinishPreviewCache
    {
        const long Limit=128L*1024*1024;
        sealed class Entry
        {
            public object Owner,Value;
            public string Key;
            public long Bytes;
            public Action Release;
        }
        static readonly LinkedList<Entry> idle=new();
        static long bytes;
        static readonly List<string> history=new();
        static string preferences;
        static void LoadHistory()
        {
            var key=IslandSaveSlot.FinishPreference;
            if(preferences==key)return;
            preferences=key;
            history.Clear();
            history.AddRange(PlayerPrefs.GetString(key,"").Split('|',StringSplitOptions.RemoveEmptyEntries));
        }
        internal static void Click(string slot,string id)
        {
            LoadHistory();
            string key=slot+"/"+id;
            history.Remove(key);
            history.Insert(0,key);
            if(history.Count>64)history.RemoveAt(64);
            PlayerPrefs.SetString(preferences,string.Join("|",history));
        }
        internal static int Rank(string slot,string id)
        {
            LoadHistory();
            int index=history.IndexOf(slot+"/"+id);
            return index<0?int.MaxValue:index;
        }
        internal static long Size(Mesh mesh)=>Math.Max(1024L,UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(mesh));
        static LinkedListNode<Entry> Find(object owner,string key)
        {
            for(var node=idle.Last;node!=null;node=node.Previous)
                if(ReferenceEquals(node.Value.Owner,owner)&&node.Value.Key==key)return node;
            return null;
        }
        internal static bool Has(object owner,string key)=>Find(owner,key)!=null;
        static void Drop(LinkedListNode<Entry> node,bool release)
        {
            idle.Remove(node);
            bytes-=node.Value.Bytes;
            if(release)node.Value.Release();
        }
        internal static T Take<T>(object owner,string key) where T:class
        {
            var node=Find(owner,key);
            if(node==null)return null;
            Drop(node,false);
            return (T)node.Value.Value;
        }
        internal static void Store(object owner,string key,object value,long size,Action release,bool speculative=false)
        {
            var existing=Find(owner,key);
            if(existing!=null)Drop(existing,true);
            if(size>Limit){release();return;}
            while(bytes+size>Limit)Drop(idle.First,true);
            var entry=new Entry{Owner=owner,Key=key,Value=value,Release=release,Bytes=size};
            if(speculative)idle.AddFirst(entry);else idle.AddLast(entry);
            bytes+=size;
        }
        internal static void Clear(object owner)
        {
            for(var node=idle.First;node!=null;)
            {
                var next=node.Next;
                if(ReferenceEquals(node.Value.Owner,owner))Drop(node,true);
                node=next;
            }
        }
    }
}
