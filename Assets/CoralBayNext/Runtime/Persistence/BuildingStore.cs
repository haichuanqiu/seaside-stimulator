using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingStore
    {
        public string Path {get;}
        readonly Func<string,bool> exists;
        readonly Func<BuildingDocument,BuildingNode,bool> canRestore;
        readonly Action<string> reportRecovery;
        public BuildingStore(string path,Func<string,bool> exists,Func<BuildingDocument,BuildingNode,bool> canRestore=null,Action<string> reportRecovery=null)
        {Path=path;this.exists=exists;this.canRestore=canRestore;this.reportRecovery=reportRecovery ?? (message => UnityEngine.Debug.LogWarning(message));}
        static BuildingDocument Parse(string json)
        {
            var root=JObject.Parse(json);if(root.Count!=3||root["version"]==null||root["documentId"]==null||root["nodes"]?.Type!=JTokenType.Array)throw new InvalidDataException("布局文件结构无效。");
            return root.ToObject<BuildingDocument>(JsonSerializer.Create(new JsonSerializerSettings{MissingMemberHandling=MissingMemberHandling.Error}));
        }
        public BuildingDocument Decode(string json)
        {
            var document = Parse(json);
            document.Validate(exists);
            return document;
        }
        void Recover(BuildingDocument document,int skipped)
        {
            int removed=document.RecoverSavedNodes(exists,skipped,canRestore);
            if (removed>0) reportRecovery($"已恢复岛屿布局，保留 {document.nodes.Count} 个节点；跳过 {removed} 个损坏或失去依赖的节点。");
        }
        public BuildingDocument DecodeSaved(string json)
        {
            var document=BuildingDocument.ParseSavedNodes(json,out var skipped);
            Recover(document,skipped);
            return document;
        }
        public async Task<BuildingDocument> LoadOrDefaultAsync(string defaultLayout, CancellationToken cancellation)
        {
            int skipped=0;
            var saved=File.Exists(Path);
            var document = await Task.Run(() => saved
                ? BuildingDocument.ParseSavedNodes(File.ReadAllText(Path,Encoding.UTF8),out skipped)
                : Parse(defaultLayout), cancellation);
            cancellation.ThrowIfCancellationRequested();
            // The definition lookup uses Unity assets and must run on the caller's context.
            if(saved)Recover(document,skipped);
            else document.Validate(exists);
            return document;
        }
        public string Encode(BuildingDocument document){document.Validate(exists);return SerializeSnapshot(document);}
        public static string SerializeSnapshot(BuildingDocument document) => JsonConvert.SerializeObject(document, Formatting.Indented);
        public BuildingDocument Load()=>DecodeSaved(File.ReadAllText(Path,Encoding.UTF8));
        public void Save(BuildingDocument document)
        {
            var json=Encode(document);Decode(json);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));string temp=Path+".tmp";
            try{using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=Encoding.UTF8.GetBytes(json);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}if(File.Exists(Path))File.Replace(temp,Path,Path+".bak");else File.Move(temp,Path);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
