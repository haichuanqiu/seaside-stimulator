using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{

    [Preserve]
    public sealed class ItemNodeCodec : SpecialNodeCodec
    {
        public override string Type => ItemNode.Kind;
        public override string[] Fields => new[] { "itemId","dimensions","surfaceMaterials","surfaceColors","parts" };
        public override string[] OptionalFields => new[] { "dimensions","surfaceMaterials","surfaceColors","parts" };
        public override BuildingNode Create() => new ItemNode();
        public override bool MovesChildren(BuildingNode node) => ((ItemNode)node).Has<DeckPart>();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)
        {
            foreach (var part in ((ItemNode)parent).Parts)
                if (part.Accepts(child)) return true;
            return false;
        }
        public override void Validate(BuildingNode node, BuildingDocument document, Func<string,bool> exists)
        {
            var item = (ItemNode)node;
            if (string.IsNullOrEmpty(item.itemId) || !exists(item.itemId))
                throw new InvalidOperationException("物品定义不存在："+item.itemId);
            var size = item.dimensions;
            if (!(size.x > 0 && size.y > 0 && size.z > 0 && size.x <= 10 && size.y <= 10 && size.z <= 10))
                throw new InvalidOperationException("物品各轴缩放须大于零且不超过 10。");
            foreach (var part in item.Parts) part.Validate(item,document);
        }
        public override void RemapCopiedReferences(BuildingNode node,IReadOnlyDictionary<string,string> ids)
        {
            var item = (ItemNode)node;
            for (int i=item.Parts.Count-1;i>=0;i--) item.Parts[i].Remap(item,ids);
        }
        public override IEnumerable<string> References(BuildingNode node)
        {
            foreach (var part in ((ItemNode)node).Parts)
                foreach (var id in part.References) yield return id;
        }
        public override void DetachRemoved(BuildingNode node,ISet<string> removed)
        {
            var item=(ItemNode)node;
            for (int i=item.Parts.Count-1;i>=0;i--)
            {
                var part=item.Parts[i];
                if (part.Detach(item,removed)) item.RemovePart(part);
            }
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var item=(ItemNode)node;
            writer.WritePropertyName("itemId");
            writer.WriteValue(item.itemId);
            if (item.dimensions != Vector3.one)
            {
                writer.WritePropertyName("dimensions");
                WriteVector(writer,item.dimensions);
            }
            if (item.surfaceMaterials.Count > 0)
            {
                writer.WritePropertyName("surfaceMaterials");
                JObject.FromObject(item.surfaceMaterials).WriteTo(writer);
            }
            if (item.surfaceColors.Count > 0)
            {
                writer.WritePropertyName("surfaceColors");
                JObject.FromObject(item.surfaceColors).WriteTo(writer);
            }
            if (item.Parts.Count == 0) return;
            writer.WritePropertyName("parts");
            writer.WriteStartObject();
            foreach (var part in item.Parts)
            {
                writer.WritePropertyName(ItemParts.Key(part));
                writer.WriteStartObject();
                part.Write(writer);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        public override void Read(JObject data,BuildingNode node)
        {
            var item = (ItemNode)node;
            item.itemId = (string)data["itemId"];
            if (data.TryGetValue("dimensions",out var size)) item.dimensions = ReadVector(size);
            if (data.TryGetValue("surfaceMaterials",out var m))
                item.surfaceMaterials = m.ToObject<Dictionary<string,string>>() ?? throw new JsonSerializationException("Missing materials");
            if (data.TryGetValue("surfaceColors",out var colors))
                item.surfaceColors = colors.ToObject<Dictionary<string,string>>() ?? throw new JsonSerializationException("Missing colors");
            if (!data.TryGetValue("parts",out var parts)) return;
            if (parts is not JObject values) throw new JsonSerializationException("Expected item parts.");
            foreach (var entry in values.Properties())
            {
                if (entry.Value is not JObject fields) throw new JsonSerializationException("Expected item part data.");
                var part = ItemParts.Create(entry.Name);
                part.Read(fields);
                item.AddPart(part);
            }
        }
    }
}
