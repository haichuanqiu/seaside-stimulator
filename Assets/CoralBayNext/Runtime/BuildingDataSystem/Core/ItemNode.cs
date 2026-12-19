using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    // The node owns only common placement data. Parts are per-instance and never shared with a preset.
    public sealed class ItemNode : SpatialNode
    {
        public const string Kind = "item";
        public override string Type => Kind;
        public override string AssetId => itemId;
        public string itemId;
        public Vector3 dimensions = Vector3.one;
        public Dictionary<string,string> surfaceMaterials = new(), surfaceColors = new();

        List<ItemPart> parts;
        public IReadOnlyList<ItemPart> Parts => parts ?? (IReadOnlyList<ItemPart>)Array.Empty<ItemPart>();

        public T Get<T>() where T : class
        {
            if (parts != null)
                foreach (var part in parts)
                    if (part is T match) return match;
            return null;
        }

        public bool Has<T>() where T : class => Get<T>() != null;

        public T RequirePart<T>() where T : ItemPart =>
            Get<T>() ?? throw new InvalidOperationException($"Missing {typeof(T).Name} on {itemId} ({id}).");

        public ItemNode AddPart(ItemPart part)
        {
            if (part == null) throw new ArgumentNullException(nameof(part));
            parts ??= new List<ItemPart>();
            foreach (var other in parts)
                if (other.Family == part.Family)
                    throw new InvalidOperationException($"Duplicate part {part.Family.Name} on {itemId}.");
            parts.Add(part);
            return this;
        }

        internal void RemovePart(ItemPart part) => parts?.Remove(part);

        public T Ensure<T>() where T : ItemPart, new()
        {
            if (Get<T>() is T existing) return existing;
            var part = new T();
            AddPart(part);
            return part;
        }

        public void EditShape(BuildingDocument document, Action edit)
        {
            var assembly = Get<IShapeAssembly>();
            if (assembly == null) edit();
            else assembly.EditShape(document, this, edit);
        }

        public override BuildingNode Copy()
        {
            var copy = new ItemNode {
                id = id, parentId = parentId, itemId = itemId, transform = transform.Copy(),
                dimensions = dimensions, surfaceMaterials = new(surfaceMaterials), surfaceColors = new(surfaceColors)
            };
            if (parts != null)
                foreach (var part in parts) copy.AddPart(part.Copy());
            return copy;
        }
    }

    // Stable keys belong to the content schema. Never resolve user-provided CLR type names.
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ItemPartKeyAttribute : Attribute
    {
        public string Key { get; }
        public ItemPartKeyAttribute(string key) => Key = key;
    }

    public abstract class ItemPart
    {
        public virtual bool IsAttachment => false;
        public virtual Type Family => GetType();
        public virtual ItemPart Copy() => (ItemPart)MemberwiseClone();
        public abstract void Write(JsonWriter writer);
        public abstract void Read(JObject data);
        public virtual void Validate(ItemNode item, BuildingDocument document) { }
        public virtual bool Accepts(BuildingNode child) => false;
        public virtual IEnumerable<string> References => Array.Empty<string>();
        public virtual void Remap(ItemNode owner, IReadOnlyDictionary<string,string> ids) { }
        public virtual bool Detach(ItemNode owner, ISet<string> removed) => false;
        protected static void Fields(JObject data, params string[] allowed)
        {
            foreach (var field in data.Properties())
                if (!allowed.Contains(field.Name)) throw new JsonSerializationException("Unexpected part field " + field.Name);
        }
    }

    public static class ItemParts
    {
        static readonly Dictionary<string,Type> byKey = new(StringComparer.Ordinal);
        static readonly Dictionary<Type,string> byType = new();

        static ItemParts()
        {
            foreach (var type in typeof(ItemPart).Assembly.GetTypes())
            {
                if (type.IsAbstract || !typeof(ItemPart).IsAssignableFrom(type)) continue;
                var attribute = (ItemPartKeyAttribute)Attribute.GetCustomAttribute(type,typeof(ItemPartKeyAttribute));
                if (string.IsNullOrWhiteSpace(attribute?.Key))
                    throw new InvalidOperationException("Missing item part key on " + type.Name);
                byKey.Add(attribute.Key,type);
                byType.Add(type,attribute.Key);
            }
        }

        public static IEnumerable<string> Keys => byKey.Keys;
        public static bool Matches<T>(string key) where T : ItemPart =>
            byKey.TryGetValue(key,out var type) && typeof(T).IsAssignableFrom(type);
        public static string Key(ItemPart part) => byType[part.GetType()];
        public static ItemPart Create(string key) => byKey.TryGetValue(key,out var type)
            ? (ItemPart)Activator.CreateInstance(type)
            : throw new JsonSerializationException("Unknown item part " + key);
    }
}
