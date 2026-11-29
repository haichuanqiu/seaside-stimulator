using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Building Item Catalog")]
    public sealed class BuildingItemCatalog:ScriptableObject
    {
        public List<BuildingDefinition> items=new List<BuildingDefinition>();
        readonly Dictionary<string,BuildingDefinition> byId = new Dictionary<string,BuildingDefinition>(StringComparer.Ordinal);
        int indexedCount = -1;

        public int Version { get; private set; }
        void Invalidate() { indexedCount = -1; Version++; }
        void OnEnable() => Invalidate();
        void OnValidate() => Invalidate();
        public BuildingDefinition FindDefinition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (indexedCount != items.Count)
            {
                byId.Clear();
                foreach (var item in items)
                    if (item && !string.IsNullOrEmpty(item.id)) byId.TryAdd(item.id,item);
                indexedCount = items.Count;
            }
            return byId.TryGetValue(id,out var found) ? found : null;
        }
        public BuildingItemDefinition Find(string id)=>FindDefinition(id) as BuildingItemDefinition;
        public IEnumerable<BuildingDefinition> Creatable=>items.Where(item=>item&&item.canCreateDirectly);
        public void Register(BuildingDefinition definition){if(!items.Contains(definition)){items.Add(definition);Invalidate();}}
        public bool Contains(string id){var item=Find(id);return item&&item.prefab;}
        public IEnumerable<BuildingItemDefinition> ReplacementsFor(BuildingItemDefinition source)=>
            ReplacementDefinitions(source).OfType<BuildingItemDefinition>();
        public IEnumerable<BuildingDefinition> ReplacementDefinitions(BuildingDefinition source)=>
            !source||string.IsNullOrWhiteSpace(source.itemType)?Enumerable.Empty<BuildingDefinition>():
            Creatable.Where(item=>item.IsAvailable && source.CanReplaceWith(item));
        public void Validate(){Invalidate();var ids=new HashSet<string>();foreach(var item in items)if(!item||string.IsNullOrWhiteSpace(item.id)||!ids.Add(item.id)||string.IsNullOrWhiteSpace(item.displayName)||(item is BuildingItemDefinition ordinary&&!ordinary.prefab))throw new InvalidOperationException("物品目录缺少定义、重复 ID 或缺少 prefab。");}
    }
}
