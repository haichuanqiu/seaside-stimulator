using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CoralBayNext.Model.Buildings
{
    // Strict loading and partial recovery use the same current-format envelope.
    internal static class SavedLayoutReader
    {
        internal static JObject ReadRoot(string json)
        {
            var root = JObject.Parse(json);
            if (root["version"]?.Type != JTokenType.Integer || (long)root["version"] != BuildingDocument.CurrentVersion)
                throw new System.IO.InvalidDataException("不支持该布局版本。");
            if (root.Count != 3 || root["documentId"]?.Type != JTokenType.String ||
                string.IsNullOrWhiteSpace((string)root["documentId"]) || root["nodes"] is not JArray)
                throw new System.IO.InvalidDataException("布局文件结构无效。");
            return root;
        }

        internal static BuildingDocument ParseSavedNodes(string json,out int skipped)
        {
            var doc=new BuildingDocument();
            IEnumerable<JToken> entries;
            skipped=0;
            try
            {
                var root = ReadRoot(json);
                doc.documentId = (string)root["documentId"];
                entries = (JArray)root["nodes"];
            }
            catch(JsonException)
            {
                if (!Regex.IsMatch(json,@"^\s*\{\s*\x22version\x22\s*:\s*" + BuildingDocument.CurrentVersion + @"\s*,"))
                    throw new System.IO.InvalidDataException("无法确定布局版本。");
                // Recover complete top-level entries either side of a malformed value,
                // including all complete records preceding a truncated final object.
                var key=Regex.Match(json,@"\x22documentId\x22\s*:\s*\x22([\w-]+)\x22");
                if (!key.Success) throw new System.IO.InvalidDataException("无法确定布局标识。");
                doc.documentId = key.Groups[1].Value;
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
    }
}
