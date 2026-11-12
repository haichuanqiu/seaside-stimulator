using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Definitions contain shared assets only; placed instance state lives in the document.
 [CreateAssetMenu(menuName="Coral Construction/Catalog",fileName="ConstructionCatalog")]
 public sealed class ConstructionCatalog : ScriptableObject {
  [SerializeField] List<ConstructionItem> items=new List<ConstructionItem>();
  public IReadOnlyList<ConstructionItem> Items=>items.AsReadOnly();
  public bool TryGetItem(string id,out ConstructionItem item){item=null;if(string.IsNullOrEmpty(id))return false;foreach(var e in items)if(e && e.Id==id){item=e;return true;}return false;}
  public bool TryGet(string id,out GameObject prefab){prefab=null;if(!TryGetItem(id,out var item))return false;prefab=item.Prefab;return prefab;}
  public IEnumerable<ConstructionItem> WithTag(string tag){foreach(var item in items)if(item && item.HasTag(tag))yield return item;}
  public void Validate(){var ids=new HashSet<string>(StringComparer.Ordinal);foreach(var item in items){if(!item)throw new InvalidOperationException("Catalog contains a missing item.");item.Validate();if(!ids.Add(item.Id))throw new InvalidOperationException("Duplicate item ID: "+item.Id);}}
 }
}
