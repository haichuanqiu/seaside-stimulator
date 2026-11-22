using System;
using System.IO;
using CoralBayNext.Model.Buildings;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // The durable intent is replayed on startup if a crash interrupts the two-file commit.
    internal static class ConstructionJournal
    {
        [Serializable] sealed class Record {public string islandId,layoutJson,economyJson;}
        static string JournalPath(string economyPath)=>Path.Combine(Path.GetDirectoryName(economyPath),"ConstructionCommit.json");
        public static void Commit(string economyPath,string islandId,string layout,string economy)
        {
            var journal=JournalPath(economyPath);
            if(File.Exists(journal))throw new InvalidOperationException("存在尚未恢复的建筑交易。");
            Directory.CreateDirectory(Path.GetDirectoryName(economyPath));
            var json=JsonUtility.ToJson(new Record{islandId=islandId,layoutJson=layout,economyJson=economy});
            IslandSaveSlot.WriteAtomic(journal,json);Recover(economyPath);
        }
        public static void Recover(string economyPath)
        {
            var journal=JournalPath(economyPath);var folder=Path.GetDirectoryName(economyPath);
            if(!File.Exists(journal))return;
            var record=JsonUtility.FromJson<Record>(File.ReadAllText(journal));
            if(record==null||string.IsNullOrEmpty(record.islandId)||!System.Linq.Enumerable.All(record.islandId,c=>char.IsLetterOrDigit(c)||c=='-'||c=='_')||string.IsNullOrEmpty(record.layoutJson)||string.IsNullOrEmpty(record.economyJson))throw new InvalidDataException("建筑交易记录损坏，禁止覆盖存档。");
            var layoutPath=Path.Combine(folder,"BuildingLayouts",record.islandId+".json");
            new BuildingStore(layoutPath,_=>true).Decode(record.layoutJson);
            var economy=JObject.Parse(record.economyJson);
            var timeType=economy["settledAtUtc"]?.Type;
            if((int?)economy["version"]!=1||economy["wallet"]?.Type!=JTokenType.Integer||(long)economy["wallet"]<0||economy["islands"]?.Type!=JTokenType.Array||economy["construction"]?.Type!=JTokenType.Array||(timeType!=JTokenType.String&&timeType!=JTokenType.Date))throw new InvalidDataException("建筑交易中的经济数据无效，禁止覆盖存档。");
            IslandSaveSlot.WriteAtomic(layoutPath,record.layoutJson);
            IslandSaveSlot.WriteAtomic(economyPath,record.economyJson);
            File.Delete(journal);
        }
        public static bool HasPending(string economyPath)=>File.Exists(JournalPath(economyPath));
    }
}
