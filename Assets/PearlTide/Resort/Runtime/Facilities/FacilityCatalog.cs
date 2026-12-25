using System;
using UnityEngine;

namespace PearlResort
{
    [Serializable] public class Furnishing
    {
        public Kind kind;
        public Design design;
        public string[] tags;
        public Vector3 size;
        public Vector3 modelScale=Vector3.one;
        public bool sit;
        public bool Has(string tag)
        {
            foreach(var t in tags)if(t==tag||t.StartsWith(tag+".",StringComparison.Ordinal))return true;
            return false;
        }
    }

    [Serializable] public class ItemRequirement
    {
        public Kind example;
        public bool exact, sit;
        public string[] all=Array.Empty<string>(),any=Array.Empty<string>(),none=Array.Empty<string>();
        public float minLength;
        public bool Matches(Furnishing item)
        {
            if(item==null||exact&&item.kind!=example||sit&&!item.sit||item.size.x<minLength)return false;
            foreach(var t in all)if(!item.Has(t))return false;
            foreach(var t in none)if(item.Has(t))return false;
            return any.Length==0||Array.Exists(any,item.Has);
        }
    }

    public class FacilityCatalog:ScriptableObject
    {
        [Serializable] public struct Decoration
        {
            public Kind kind;
            public Vector3 offset;
            public float yaw;
        }
        public Decoration[] lounge=Array.Empty<Decoration>();
        public Design boardwalk;
        public Furnishing[] items;
        public ItemRequirement reception,table,seat,candle,bed,lamp;
        public Material ghost;
        public float seatDistance=1.25f, tolerance=.44f, minDrop=.24f,maxDrop=.36f;
        public Furnishing Get(Kind kind)=>Array.Find(items,x=>x.kind==kind);
        public Design[] Extend(Design[] source)
        {
            var result=new Design[Enum.GetValues(typeof(Kind)).Length];
            Array.Copy(source,result,source.Length);
            foreach(var item in items)result[(int)item.kind]=item.design;
            result[(int)Kind.Boardwalk]=boardwalk;
            return result;
        }
    }
}
