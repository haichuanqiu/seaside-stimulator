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
        public BuildingStore(string path,Func<string,bool> exists){Path=path;this.exists=exists;}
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
        public async Task<BuildingDocument> LoadOrDefaultAsync(string defaultLayout, CancellationToken cancellation)
        {
            var document = await Task.Run(() => Parse(File.Exists(Path)
                ? File.ReadAllText(Path, Encoding.UTF8) : defaultLayout), cancellation);
            cancellation.ThrowIfCancellationRequested();
            // The definition lookup uses Unity assets and must run on the caller's context.
            document.Validate(exists);
            return document;
        }
        public string Encode(BuildingDocument document){document.Validate(exists);return SerializeSnapshot(document);}
        public static string SerializeSnapshot(BuildingDocument document) => JsonConvert.SerializeObject(document, Formatting.Indented);
        public BuildingDocument Load()=>Decode(File.ReadAllText(Path,Encoding.UTF8));
        public void Save(BuildingDocument document)
        {
            var json=Encode(document);Decode(json);Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));string temp=Path+".tmp";
            try{using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){var bytes=Encoding.UTF8.GetBytes(json);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}if(File.Exists(Path))File.Replace(temp,Path,Path+".bak");else File.Move(temp,Path);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
