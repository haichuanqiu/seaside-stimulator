using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    // A codec owns only the fields specific to one special node type.
    [Preserve]
    public abstract class SpecialNodeCodec
    {
        public abstract string Type { get; }
        public abstract string[] Fields { get; }
        public virtual string[] OptionalFields=>Array.Empty<string>();
        public abstract BuildingNode Create();
        public abstract void Write(JsonWriter writer, BuildingNode node);
        public abstract void Read(JObject data, BuildingNode node);
        public virtual void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists) { }
        // Container and editing policies live with the special node type, not in the document.
        public virtual bool AcceptsChild(BuildingNode parent,BuildingNode child)=>false;
        public virtual bool AllowsReparenting(BuildingNode node)=>true;
        public virtual bool AcceptsReparentedChild(BuildingNode parent,BuildingNode child)=>false;
        public virtual bool MoveDescendantsWhenDuplicated(BuildingNode node)=>false;
        public virtual IEnumerable<string> References(BuildingNode node) => Array.Empty<string>();
        public virtual void DetachRemoved(BuildingNode node, ISet<string> removed) { }
        public virtual void ValidateIndividual(BuildingNode node, BuildingDocument document, Func<string,bool> exists) =>
            Validate(node,document,exists);
        public virtual void FindConflicts(BuildingDocument document, BuildingNode node,
            IReadOnlyDictionary<string,int> order, ISet<string> bad) { }
        public virtual bool MovesChildren(BuildingNode node) => false;
        public virtual void RemapCopiedReferences(BuildingNode node,IReadOnlyDictionary<string,string> ids) { }
        public virtual void AfterDocumentEdited(BuildingNode node,BuildingDocument document) { }
        public static void WriteVector(JsonWriter writer,Vector3 value)
        {
            writer.WriteStartObject();writer.WritePropertyName("x");writer.WriteValue(value.x);writer.WritePropertyName("y");writer.WriteValue(value.y);writer.WritePropertyName("z");writer.WriteValue(value.z);writer.WriteEndObject();
        }
        public static Vector3 ReadVector(JToken token)
        {
            var p=token as JObject;if(p==null||p.Count!=3||p["x"]==null||p["y"]==null||p["z"]==null)throw new JsonSerializationException("向量无效。");
            return new Vector3((float)p["x"],(float)p["y"],(float)p["z"]);
        }
    }

    public static class SpecialNodeCodecs
    {
        static readonly Dictionary<string,SpecialNodeCodec> codecs=Discover();
        static Dictionary<string,SpecialNodeCodec> Discover()
        {
            var result=new Dictionary<string,SpecialNodeCodec>();
            foreach(var type in typeof(SpecialNodeCodec).Assembly.GetTypes().Where(t=>!t.IsAbstract&&typeof(SpecialNodeCodec).IsAssignableFrom(t)))
            {
                var codec=(SpecialNodeCodec)Activator.CreateInstance(type);
                if(string.IsNullOrWhiteSpace(codec.Type)||result.ContainsKey(codec.Type)||codec.Type=="group")throw new InvalidOperationException("特殊节点类型为空或重复："+codec.Type);
                result.Add(codec.Type,codec);
            }
            return result;
        }
        public static SpecialNodeCodec Find(string type)=>type!=null&&codecs.TryGetValue(type,out var codec)?codec:null;
    }
}
