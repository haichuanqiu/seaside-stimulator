using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace PearlTide.Model.Buildings
{
    public struct SuspensionAnchor
    {
        public string nodeId, environmentPath;
        public Vector3 localPoint, fallback;
        public Vector3? worldPoint;

        internal void Write(JsonWriter w)
        {
            w.WriteStartObject();
            w.WritePropertyName("node"); w.WriteValue(nodeId);
            w.WritePropertyName("environment"); w.WriteValue(environmentPath);
            w.WritePropertyName("point"); SpecialNodeCodec.WriteVector(w, localPoint);
            if (worldPoint.HasValue) { w.WritePropertyName("worldPoint"); SpecialNodeCodec.WriteVector(w, worldPoint.Value); }
            w.WritePropertyName("fallback"); SpecialNodeCodec.WriteVector(w, fallback);
            w.WriteEndObject();
        }

        internal static SuspensionAnchor Read(JToken value) => new SuspensionAnchor {
            worldPoint = value["worldPoint"] == null ? (Vector3?)null : SpecialNodeCodec.ReadVector(value["worldPoint"]),
            nodeId = (string)value["node"], environmentPath = (string)value["environment"],
            localPoint = SpecialNodeCodec.ReadVector(value["point"]), fallback = SpecialNodeCodec.ReadVector(value["fallback"])
        };
    }

    [Preserve, ItemPartKey("suspension")]
    public sealed class SuspensionPart : ItemPart
    {
        public override bool IsAttachment => true;
        public SuspensionAnchor[] ends;
        public override void Validate(ItemNode item, BuildingDocument document)
        {
            if (ends == null || ends.Length == 0)
                throw new InvalidOperationException("Missing suspension anchors on " + item.id);
        }
        public override ItemPart Copy() => new SuspensionPart { ends = (SuspensionAnchor[])ends?.Clone() };
        public override IEnumerable<string> References
        {
            get { if (ends != null) foreach (var end in ends) yield return end.nodeId; }
        }
        public override void Remap(ItemNode owner,IReadOnlyDictionary<string,string> ids)
        {
            if (ends == null) return;
            for (int i=0;i<ends.Length;i++)
                if (ids.TryGetValue(ends[i].nodeId ?? "",out var support)) ends[i].nodeId = support;
        }
        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("ends");
            writer.WriteStartArray();
            foreach (var end in ends) end.Write(writer);
            writer.WriteEndArray();
        }
        public override void Read(JObject data)
        {
            Fields(data,"ends");
            if (data["ends"] is not JArray points || points.Count < 1)
                throw new JsonSerializationException("Invalid suspension points.");
            ends = points.Select(SuspensionAnchor.Read).ToArray();
        }
    }

    [Preserve, ItemPartKey("curtain")]
    public sealed class CurtainPart : ItemPart
    {
        public bool open = true;
        public string windowId;
        public int baySide = -1;
        public Vector3 freeDimensions = Vector3.one;
        public override IEnumerable<string> References { get { if (windowId != null) yield return windowId; } }
        public void Release(ItemNode item)
        {
            item.dimensions = freeDimensions;
            windowId = null;
            baySide = -1;
        }
        public override bool Detach(ItemNode owner,ISet<string> removed)
        {
            if (windowId != null && removed.Contains(windowId)) Release(owner);
            return false;
        }
        public override void Remap(ItemNode owner,IReadOnlyDictionary<string,string> ids)
        {
            if (windowId == null) return;
            if (ids.TryGetValue(windowId,out var replacement)) windowId = replacement;
            else Release(owner);
        }
        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("open");
            writer.WriteValue(open);
            if (windowId == null) return;
            writer.WritePropertyName("window");
            writer.WriteValue(windowId);
            if (baySide >= 0) { writer.WritePropertyName("baySide"); writer.WriteValue(baySide); }
            writer.WritePropertyName("freeDimensions");
            SpecialNodeCodec.WriteVector(writer,freeDimensions);
        }
        public override void Read(JObject data)
        {
            Fields(data,"open","window","freeDimensions","baySide");
            baySide = (int?)data["baySide"] ?? -1;
            open = (bool)data["open"];
            windowId = (string)data["window"];
            if (windowId != null) freeDimensions = SpecialNodeCodec.ReadVector(data["freeDimensions"]);
        }
    }

    // Independent dimensions are already persisted by ItemNode.
    [Preserve, ItemPartKey("volume-handles")]
    public sealed class VolumeHandlesPart : ItemPart, IVolumeHandles
    {
        public override void Write(JsonWriter writer) { }
        public override void Read(JObject data) => Fields(data);
    }

    [Preserve, ItemPartKey("passage")]
    public sealed class PassagePart : ItemPart, IChildSurface, IVolumeHandles
    {
        public override bool Accepts(BuildingNode child) =>
            child is BezierStairNode || child is BoardwalkNode { IsRailing:false };
        public override void Write(JsonWriter writer) { }
        public override void Read(JObject data) => Fields(data);
        public static ItemNode Occupant(BuildingDocument document,string id,string key) =>
            document.nodes.OfType<ItemNode>().FirstOrDefault(item =>
                item.Get<PassageLandingLink>() is { } link && link.hostId == id && link.key == key);
    }

    [Preserve, ItemPartKey("landing")]
    public sealed class PassageLandingLink : ItemPart
    {
        public override bool IsAttachment => true;
        public string hostId, key;
        public PassageLandingLink() { }
        public PassageLandingLink(string hostId,string key) { this.hostId=hostId; this.key=key; }
        public override IEnumerable<string> References { get { yield return hostId; } }
        public override bool Detach(ItemNode owner,ISet<string> removed) => removed.Contains(hostId);
        public override void Remap(ItemNode owner,IReadOnlyDictionary<string,string> ids)
        {
            if (ids.TryGetValue(hostId,out var host)) hostId = host;
            else owner.RemovePart(this);
        }
        public override void Validate(ItemNode item,BuildingDocument document)
        {
            if (document.Find(hostId) is not ItemNode host || !host.Has<PassagePart>() ||
                key is not ("lower" or "upper") || PassagePart.Occupant(document,hostId,key)!=item)
                throw new InvalidOperationException("廊道连接无效或端点重复占用。");
        }
        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("hostId"); writer.WriteValue(hostId);
            writer.WritePropertyName("key"); writer.WriteValue(key);
        }
        public override void Read(JObject data)
        {
            Fields(data,"hostId","key");
            hostId=(string)data["hostId"];
            key=(string)data["key"];
        }
    }

}
