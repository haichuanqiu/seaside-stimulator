using System.Collections.Generic;
using CoralBay.WalkIn;
using UnityEditor;
using UnityEngine;

namespace CoralBay.IslandNavigation.Editor {
 public static class SetupWalkInSlidingDoors {
  [MenuItem("Tools/Coral Bay/Setup Walk In Sliding Doors")]
  public static void Setup() {
   const string path = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
   var root = PrefabUtility.LoadPrefabContents(path);
   try {
    int count = 0;
    foreach (var parent in root.GetComponentsInChildren<Transform>(true)) {
     var panels = new List<Transform>();
     foreach (Transform child in parent) if (child.name == "Sliding door panel") panels.Add(child);
     if (panels.Count != 6) continue;
     panels.Sort((a, b) => a.localPosition.x.CompareTo(b.localPosition.x));
     var glass = panels[0].Find("Sliding door glass");
     if (!glass) continue;
     var door = parent.GetComponent<WalkInSlidingDoor>();
     if (!door) door = parent.gameObject.AddComponent<WalkInSlidingDoor>();
     door.panels = panels.GetRange(1, 4).ToArray();
     door.panelWidth = Mathf.Abs(panels[1].localPosition.x - panels[0].localPosition.x);
     door.height = glass.localScale.y;
     var trigger = parent.GetComponent<BoxCollider>();
     if (!trigger) trigger = parent.gameObject.AddComponent<BoxCollider>();
     trigger.isTrigger = true;
     trigger.center = Vector3.zero;
     trigger.size = new Vector3(4 * door.panelWidth + 2.4f, door.height + 1.4f, 5.2f);
     count++;
    }
    if (count == 0) { Debug.LogError("No baked sliding doors found"); return; }
    PrefabUtility.SaveAsPrefabAsset(root, path);
    AssetDatabase.SaveAssets();
    Debug.Log("Configured " + count + " Walk In sliding doors");
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
 }
}
