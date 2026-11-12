using System;
using System.Linq;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEngine;

namespace CoralBay.Building.Editor {
 public static class ConfigureOriginalHouses {
  const string Layout = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";

  [MenuItem("Tools/Coral Bay/Make Original Houses Editable")]
  public static void Configure() {
   var root = PrefabUtility.LoadPrefabContents(Layout);
   try {
    var hierarchy = root.GetComponent<IslandHierarchy>();
    if (!hierarchy) throw new InvalidOperationException("Missing island hierarchy");
    var houses = hierarchy.Nodes.Where(n => n.type == IslandNodeType.House).ToArray();
    var roofs = root.transform.Cast<Transform>().Where(t => t.name == "圆锥屋顶").ToList();
    var decks = root.transform.Cast<Transform>().Where(t => t.name == "海上平台").ToList();
    if (houses.Length != 6 || roofs.Count != 6 || decks.Count != 6 || houses.Any(n => !n.sceneObject || n.sceneObject.parent != root.transform))
     throw new InvalidOperationException("Layout was already configured or does not have six original houses, roofs and decks");
    foreach (var node in houses) {
     var body = node.sceneObject;
     var roof = roofs.OrderBy(t => (t.position - body.position).sqrMagnitude).First(); roofs.Remove(roof);
     var deck = decks.OrderBy(t => (t.position - body.position).sqrMagnitude).First(); decks.Remove(deck);
     var group = new GameObject(node.displayName);
     group.transform.SetParent(root.transform, false);
     group.transform.SetPositionAndRotation(body.position, body.rotation);
     body.SetParent(group.transform, true); roof.SetParent(group.transform, true); deck.SetParent(group.transform, true);
     var item = group.AddComponent<BuildingItem>(); item.id = "original-" + node.id; item.kind = "house"; item.initiallyInLayout = true;
     foreach (var n in hierarchy.Nodes.Where(n => n.id == node.id || n.parentId == node.id)) n.sceneObject = group.transform;
    }
    PrefabUtility.SaveAsPrefabAsset(root, Layout);
    AssetDatabase.SaveAssets();
    Debug.Log("Configured six original houses for the independent building editor.");
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
 }
}
