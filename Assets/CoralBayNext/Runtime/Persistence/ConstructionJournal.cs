using System;
using System.IO;
using CoralBayNext.Model.Buildings;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // The durable intent is replayed on startup if a crash interrupts the two-file commit.
    public static class ConstructionJournal
    {
        [Serializable] sealed class Record {public string islandId,layoutJson,economyJson; public IslandSaveAttachment attachment;}
        static string JournalPath(string economyPath)=>Path.Combine(Path.GetDirectoryName(economyPath),"ConstructionCommit.json");
        public static void Commit(string economyPath,string islandId,string layout,string economy,IslandSaveAttachment attachment=null)
        {
            var journal=JournalPath(economyPath);
            if(File.Exists(journal))throw new InvalidOperationException("存在尚未恢复的建筑交易。");
            Directory.CreateDirectory(Path.GetDirectoryName(economyPath));
            if (attachment != null && (string.IsNullOrEmpty(attachment.folder) || !System.Linq.Enumerable.All(attachment.folder,char.IsLetterOrDigit) || string.IsNullOrEmpty(attachment.json)))
                throw new ArgumentException("Invalid island save attachment.");
            var record=new Record{islandId=islandId,layoutJson=layout,economyJson=economy,attachment=attachment};
            IslandSaveSlot.WriteAtomic(journal,JsonUtility.ToJson(record));
            // CommitLayout has already decoded and validated the snapshot. Only crash recovery
            // needs to read the journal back and validate data from disk.
            Apply(economyPath,journal,record);
        }
        public static void Recover(string economyPath)
        {
            var journal=JournalPath(economyPath);var folder=Path.GetDirectoryName(economyPath);
            if(!File.Exists(journal))return;
            var record=JsonUtility.FromJson<Record>(File.ReadAllText(journal));
            if(record==null||string.IsNullOrEmpty(record.islandId)||!System.Linq.Enumerable.All(record.islandId,c=>char.IsLetterOrDigit(c)||c=='-'||c=='_')||string.IsNullOrEmpty(record.layoutJson)||string.IsNullOrEmpty(record.economyJson))throw new InvalidDataException("建筑交易记录损坏，禁止覆盖存档。");
            var store=new BuildingStore(Path.Combine(folder,"BuildingLayouts",record.islandId+".json"),_=>true);
            record.layoutJson=BuildingStore.SerializeSnapshot(store.DecodeSaved(record.layoutJson));
            var economy=JObject.Parse(record.economyJson);
            var timeType=economy["settledAtUtc"]?.Type;
            if((int?)economy["version"]!=1||economy["wallet"]?.Type!=JTokenType.Integer||(long)economy["wallet"]<0||economy["islands"]?.Type!=JTokenType.Array||economy["construction"]?.Type!=JTokenType.Array||(timeType!=JTokenType.String&&timeType!=JTokenType.Date))throw new InvalidDataException("建筑交易中的经济数据无效，禁止覆盖存档。");
            Apply(economyPath,journal,record);
        }
        static void Apply(string economyPath,string journal,Record record)
        {
            var folder=Path.GetDirectoryName(economyPath);
            IslandSaveSlot.WriteAtomic(Path.Combine(folder,"BuildingLayouts",record.islandId+".json"),record.layoutJson);
            IslandSaveSlot.WriteAtomic(economyPath,record.economyJson);
            var extra = record.attachment;
            if (!string.IsNullOrEmpty(extra?.folder))
            {
                if (!System.Linq.Enumerable.All(extra.folder,char.IsLetterOrDigit) || string.IsNullOrEmpty(extra.json))
                    throw new InvalidDataException("Invalid island save attachment.");
                IslandSaveSlot.WriteAtomic(Path.Combine(folder,extra.folder,record.islandId+".json"),extra.json);
            }
            File.Delete(journal);
        }
        public static bool HasPending(string economyPath)=>File.Exists(JournalPath(economyPath));
    }
}
