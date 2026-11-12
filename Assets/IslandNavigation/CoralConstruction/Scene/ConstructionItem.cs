using System;
using System.Collections.Generic;
using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // A catalog entry is an asset, shared across every instance of that item.
 [CreateAssetMenu(menuName="Coral Construction/Item",fileName="ConstructionItem")]
 public sealed class ConstructionItem : ScriptableObject {
  [SerializeField] string id;
  [SerializeField] string displayName;
  [SerializeField] NodeKind kind=NodeKind.Object;
  [SerializeField] List<string> tags=new List<string>();
  [SerializeField] GameObject prefab;
  [SerializeField] ConstructionGroupTemplate groupTemplate;
  public string Id=>id;
  public string DisplayName=>displayName;
  public NodeKind Kind=>kind;
  public IReadOnlyList<string> Tags=>tags.AsReadOnly();
  public GameObject Prefab=>prefab;
  public ConstructionGroupTemplate GroupTemplate=>groupTemplate;
  public bool HasTag(string tag)=>!string.IsNullOrWhiteSpace(tag) && tags.Exists(t=>string.Equals(t,tag,StringComparison.OrdinalIgnoreCase));
  public void Validate(){if(string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(displayName) || (kind==NodeKind.Group?!groupTemplate:!prefab))throw new InvalidOperationException("Item needs an ID, display name and a matching prefab or group template: "+name);}
 }
}
