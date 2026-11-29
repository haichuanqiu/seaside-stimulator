using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    public sealed partial class BuildingDocument
    {
        internal static BuildingDocument ParseSavedNodes(string json,out int skipped)
        {
            var doc=new BuildingDocument();
            IEnumerable<JToken> entries;
            skipped=0;
            try
            {
                var root=JObject.Parse(json);
                if(root["documentId"]?.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)root["documentId"]))
                    doc.documentId=(string)root["documentId"];
                if(root["nodes"] is JArray records)entries=records;
                else {entries=Array.Empty<JToken>();skipped++;}
            }
            catch(JsonException)
            {
                // Recover complete top-level entries either side of a malformed value,
                // including all complete records preceding a truncated final object.
                var key=Regex.Match(json,@"\x22documentId\x22\s*:\s*\x22([\w-]+)\x22");
                if(key.Success)doc.documentId=key.Groups[1].Value;
                entries=ReadCompleteEntries(json);
                skipped++;
            }
            var ids=new HashSet<string>();
            var ambiguous=new HashSet<string>();
            foreach(var token in entries)
            {
                if(token is not JObject entry || entry["id"]?.Type!=JTokenType.String ||
                    string.IsNullOrWhiteSpace((string)entry["id"])){skipped++;continue;}
                string id=(string)entry["id"];
                if(!ids.Add(id)){ambiguous.Add(id);skipped++;continue;}
                try{doc.nodes.Add(entry.ToObject<BuildingNode>());}
                catch(Exception ex) when(IsBadRecord(ex)){skipped++;}
            }
            skipped+=doc.nodes.RemoveAll(n=>ambiguous.Contains(n.id));
            return doc;
        }

        static bool IsBadRecord(Exception ex)=>ex is JsonException or ArgumentException or InvalidOperationException or
            InvalidCastException or FormatException or OverflowException or NullReferenceException or IndexOutOfRangeException;

        static IEnumerable<JToken> ReadCompleteEntries(string json)
        {
            var array=Regex.Match(json,@"\x22nodes\x22\s*:\s*\[");
            if(!array.Success)yield break;
            // Each saved record begins with its type. A broken quote or brace in one
            // record must not hide subsequent records written by the game.
            int origin=array.Index+array.Length;
            var starts=Regex.Matches(json.Substring(origin),@"\{\s*\x22type\x22\s*:\s*\x22[^\x22]*\x22\s*,\s*\x22id\x22\s*:");
            for(int record=0;record<starts.Count;record++)
            {
                int start=origin+starts[record].Index;
                int limit=record+1<starts.Count ? origin+starts[record+1].Index : json.Length;
                int depth=0;
                bool quoted=false,escaped=false;
                for(int i=start;i<limit;i++)
                {
                    char ch=json[i];
                    if(quoted){if(escaped)escaped=false;else if(ch=='\\')escaped=true;else if(ch=='"')quoted=false;continue;}
                    if(ch=='"'){quoted=true;continue;}
                    if(ch=='{'){depth++;continue;}
                    if(ch!='}' || --depth!=0)continue;
                    JObject entry;
                    try{entry=JObject.Parse(json.Substring(start,i-start+1));}
                    catch(JsonException){break;}
                    yield return entry;
                    break;
                }
            }
        }

        void FindConflictingHouseParts(HashSet<string> bad)
        {
            foreach(var house in nodes.OfType<HouseNode>())
            {
                var floors=Children(house.id).OfType<HouseFloorNode>().ToArray();
                if(floors.Length==0){bad.Add(house.id);continue;}
                foreach(var duplicates in floors.GroupBy(f=>f.index))
                    foreach(var floor in duplicates.OrderByDescending(f=>Children(f.id).Count()).ThenBy(f=>slots[f.id]).Skip(1))
                        bad.Add(floor.id);
                foreach(var level in Children(house.id).OfType<HouseBlockNode>().GroupBy(b=>b.floorIndex))
                {
                    float Height(HouseBlockNode b)=>b.dimensions.y*b.transform.scale;
                    bool Compatible(HouseBlockNode a,HouseBlockNode b)=>
                        Math.Abs(a.transform.position.y-b.transform.position.y)<=.001f && Math.Abs(Height(a)-Height(b))<=.001f;
                    var blocks=level.ToArray();
                    if(blocks.Max(b=>b.transform.position.y)-blocks.Min(b=>b.transform.position.y)<=.001f &&
                        blocks.Max(Height)-blocks.Min(Height)<=.001f)continue;
                    var kept=new List<HouseBlockNode>();
                    foreach(var b in blocks.OrderByDescending(a=>blocks.Count(other=>Compatible(a,other))).ThenBy(a=>slots[a.id]))
                        if(kept.All(other=>Compatible(b,other)))kept.Add(b);else bad.Add(b.id);
                }
            }
        }

        internal int RecoverSavedNodes(Func<string,bool> exists,int skipped,Func<BuildingDocument,BuildingNode,bool> canRestore)
        {
            int original=nodes.Count;
            // Structural failures are removed first, so codecs and World never traverse a cycle.
            while(nodes.Count>0)
            {
                IndexCommitted();
                var bad=new HashSet<string>();
                foreach(var n in nodes)
                {
                    if(string.IsNullOrWhiteSpace(n.name)||n.name.Length>80 ||
                        (!string.IsNullOrEmpty(n.parentId) && !AcceptsChild(Find(n.parentId),n)))bad.Add(n.id);
                    var seen=new HashSet<string>();
                    for(var p=n;p!=null;p=Find(p.parentId))
                        if(!seen.Add(p.id)||seen.Count>64){bad.Add(n.id);break;}
                    if(References(n).Any(id=>!string.IsNullOrEmpty(id)&&Find(id)==null))bad.Add(n.id);
                    if(n is BoardwalkNode {curve:OffsetBezierPath fit} && !string.IsNullOrEmpty(fit.edgeHostId) && Find(fit.edgeHostId)==null)bad.Add(n.id);
                    if(canRestore!=null)
                    {
                        try{if(!canRestore(this,n))bad.Add(n.id);}
                        catch(Exception ex) when(IsBadRecord(ex)){bad.Add(n.id);}
                    }
                }
                if(bad.Count==0)
                    foreach(var n in nodes)
                    {
                        try
                        {
                            ValidateNode(n,exists,checkSiblings:false);
                            if(n is SpatialNode spatial && spatial.transform.position.sqrMagnitude>100000000)bad.Add(n.id);
                            if(n is HouseBlockNode && Find(n.parentId) is not HouseNode)bad.Add(n.id);
                        }
                        catch(Exception ex) when(IsBadRecord(ex)){bad.Add(n.id);}
                    }
                if(bad.Count==0)FindConflictingHouseParts(bad);
                if(bad.Count==0)bad.UnionWith(AnchorReferenceValidation.InvalidPaths(this));
                if(bad.Count==0 && nodes.Count>2000)bad.UnionWith(nodes.Skip(2000).Select(n=>n.id));
                if(bad.Count==0)break;
                nodes.RemoveAll(n=>bad.Contains(n.id));
            }
            Validate(exists);
            // A recovered document has the same mutable, unindexed contract as Decode.
            byId=null;children=null;slots=null;users=null;
            return original-nodes.Count+skipped;
        }
    }
}
