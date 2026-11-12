using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CoralBay.Building.Editor {
 public static class AttachOriginalHouseParts {
  const string Layout = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  [MenuItem("Tools/Coral Bay/Attach Original House Parts")]
  public static void Configure() {
   if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode before changing the prefab");
   var root = PrefabUtility.LoadPrefabContents(Layout);
   try {
    var houses = root.GetComponentsInChildren<BuildingItem>(true).Where(x => x.initiallyInLayout && x.kind == "house").ToArray();
    if (houses.Length != 6) throw new InvalidOperationException("Expected six original houses");
    var names = new[] { "房屋入口", "私人泳池", "悬空网床", "暖光壁灯", "贝塞尔水滑梯", "WalkIn Slide Path" };
    var expected = new[] { 6, 6, 6, 12, 1, 1 };
    var candidates = root.transform.Cast<Transform>().Where(t => names.Contains(t.name)).ToArray();
    for (int i = 0; i < names.Length; i++) {
     int count = candidates.Count(t => t.name == names[i]);
     if (count != expected[i]) throw new InvalidOperationException("Unexpected number of " + names[i] + ": " + count);
    }
    foreach (var part in candidates) {
     var position = part.name == "WalkIn Slide Path" && part.childCount > 0 ? part.GetChild(0).position : part.position;
     var house = houses.OrderBy(h => { var d = h.transform.position - position; return d.x*d.x + d.z*d.z; }).First();
     part.SetParent(house.transform, true);
     var marker = part.GetComponent<BuildingHousePart>(); if (!marker) marker = part.gameObject.AddComponent<BuildingHousePart>();
     marker.level = part.name == "暖光壁灯" ? BuildingLevel.Floor : BuildingLevel.Outdoor;
    }
    PrefabUtility.SaveAsPrefabAsset(root, Layout); AssetDatabase.SaveAssets();
    Debug.Log("Attached original house fixtures, slide and its interaction path to their houses.");
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
 }
}
