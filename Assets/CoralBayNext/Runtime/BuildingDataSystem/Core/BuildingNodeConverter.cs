using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingNodeConverter:JsonConverter
    {
        public override bool CanConvert(Type type)=>typeof(BuildingNode).IsAssignableFrom(type);
        public override void WriteJson(JsonWriter writer,object value,JsonSerializer serializer)
        {
            var node=(BuildingNode)value;var codec=SpecialNodeCodecs.Find(node.Type);
            if(!(node is GroupNode)&&codec==null)throw new JsonSerializationException("未知节点类型："+node.Type);
            writer.WriteStartObject();writer.WritePropertyName("type");writer.WriteValue(node.Type);
            writer.WritePropertyName("id");writer.WriteValue(node.id);writer.WritePropertyName("parentId");writer.WriteValue(node.parentId??"");
            if(node is SpatialNode spatial){writer.WritePropertyName("transform");writer.WriteStartObject();writer.WritePropertyName("position");SpecialNodeCodec.WriteVector(writer,spatial.transform.position);writer.WritePropertyName("yaw");writer.WriteValue(spatial.transform.yaw);writer.WritePropertyName("scale");writer.WriteValue(spatial.transform.scale);writer.WriteEndObject();}
            if (node is GroupNode preset && !string.IsNullOrEmpty(preset.presetId))
            {
                writer.WritePropertyName("presetId"); writer.WriteValue(preset.presetId);
            }
            if (node is GroupNode group && group.shortcutTags.Length > 0)
            {
                writer.WritePropertyName("shortcutTags");
                serializer.Serialize(writer,group.shortcutTags);
            }
            codec?.Write(writer,node);writer.WriteEndObject();
        }
        public override object ReadJson(JsonReader reader,Type type,object existing,JsonSerializer serializer)
        {
            var data=JObject.Load(reader);string kind=(string)data["type"];var codec=SpecialNodeCodecs.Find(kind);
            BuildingNode node = kind == GroupNode.Kind ? new GroupNode() : codec?.Create();
            if (node == null) throw new JsonSerializationException("未知节点类型："+kind);
            var allowed = new HashSet<string>{"type","id","parentId"};
            if (node is SpatialNode) allowed.Add("transform");
            if (codec != null) allowed.UnionWith(codec.Fields);
            if (node is GroupNode preset && data.TryGetValue("presetId",out var source))
            {
                allowed.Add("presetId");
                preset.presetId = (string)source;
            }
            if (node is GroupNode && data["shortcutTags"] != null) allowed.Add("shortcutTags");
            if (data.Properties().Any(p => !allowed.Contains(p.Name)) ||
                allowed.Any(k => data[k] == null && !(codec?.OptionalFields.Contains(k) ?? false)))
                throw new JsonSerializationException("节点字段缺失或不属于该类型。");
            node.id=(string)data["id"];node.parentId=(string)data["parentId"];
            if(node is SpatialNode spatial)
            {
                var t=data["transform"] as JObject;if(t==null||t.Count!=3||t["yaw"]==null||t["scale"]==null)throw new JsonSerializationException("变换字段无效。");
                spatial.transform=new NodeTransform{position=SpecialNodeCodec.ReadVector(t["position"]),yaw=(float)t["yaw"],scale=(float)t["scale"]};
            }
            if (node is GroupNode group && data.TryGetValue("shortcutTags",out var tags))
                group.shortcutTags = tags.ToObject<string[]>(serializer) ?? Array.Empty<string>();
            codec?.Read(data,node);
            return node;
        }
    }
}
