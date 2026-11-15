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
        public BuildingDefinition FindDefinition(string id)=>items.Find(x=>x&&x.id==id);
        public BuildingItemDefinition Find(string id)=>FindDefinition(id) as BuildingItemDefinition;
        public IEnumerable<BuildingDefinition> Creatable=>items.Where(item=>item&&item.canCreateDirectly);
        public void Register(BuildingDefinition definition){if(!items.Contains(definition))items.Add(definition);}
        public bool Contains(string id){var item=Find(id);return item&&item.prefab;}
        public IEnumerable<BuildingItemDefinition> ReplacementsFor(BuildingItemDefinition source)=>
            !source||string.IsNullOrWhiteSpace(source.itemType)?Enumerable.Empty<BuildingItemDefinition>():
            Creatable.OfType<BuildingItemDefinition>().Where(item=>item.prefab&&
                string.Equals(item.itemType,source.itemType,StringComparison.Ordinal));
        public IEnumerable<BuildingDefinition> ReplacementDefinitions(BuildingDefinition source)=>
            !source||string.IsNullOrWhiteSpace(source.itemType)?Enumerable.Empty<BuildingDefinition>():
            Creatable.Where(item=>string.Equals(item.itemType,source.itemType,StringComparison.Ordinal));
        public void Validate(){var ids=new HashSet<string>();foreach(var item in items)if(!item||string.IsNullOrWhiteSpace(item.id)||!ids.Add(item.id)||string.IsNullOrWhiteSpace(item.displayName)||(item is BuildingItemDefinition ordinary&&!ordinary.prefab))throw new InvalidOperationException("物品目录缺少定义、重复 ID 或缺少 prefab。");}
    }
}
