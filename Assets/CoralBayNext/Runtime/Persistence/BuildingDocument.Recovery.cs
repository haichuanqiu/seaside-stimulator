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
                if (root["version"]?.Type != JTokenType.Integer || (int)root["version"] != CurrentVersion)
                    throw new System.IO.InvalidDataException("不支持该布局版本。");
                if(root["documentId"]?.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)root["documentId"]))
                    doc.documentId=(string)root["documentId"];
                if(root["nodes"] is JArray records)entries=records;
                else {entries=Array.Empty<JToken>();skipped++;}
            }
            catch(JsonException)
            {
                if (!Regex.IsMatch(json,@"^\s*\{\s*\x22version\x22\s*:\s*" + CurrentVersion + @"\s*,"))
                    throw new System.IO.InvalidDataException("无法确定布局版本。");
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
                    if(!string.IsNullOrEmpty(n.parentId) && !AcceptsChild(Find(n.parentId),n))bad.Add(n.id);
                    var seen=new HashSet<string>();
                    for(var p=n;p!=null;p=Find(p.parentId))
                        if(!seen.Add(p.id)||seen.Count>64){bad.Add(n.id);break;}
                    if(References(n).Any(id=>!string.IsNullOrEmpty(id)&&Find(id)==null))bad.Add(n.id);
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
                        }
                        catch(Exception ex) when(IsBadRecord(ex)){bad.Add(n.id);}
                    }
                if (bad.Count == 0)
                    foreach (var node in nodes)
                        SpecialNodeCodecs.Find(node.Type)?.FindConflicts(this,node,slots,bad);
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
