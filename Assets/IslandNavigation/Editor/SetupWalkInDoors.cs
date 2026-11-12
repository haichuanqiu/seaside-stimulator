using CoralBay.WalkIn;
using UnityEditor;
using UnityEngine;

namespace CoralBay.IslandNavigation.Editor {
 public static class SetupWalkInDoors {
  [MenuItem("Tools/Coral Bay/Setup Walk In Doors")]
  public static void Setup() {
   const string path = "Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
   var root = PrefabUtility.LoadPrefabContents(path);
   try {
    int count = 0;
    foreach (var hinge in root.GetComponentsInChildren<Transform>(true)) {
     if (hinge.name != "Door hinge" || !hinge.parent) continue;
     var leaf = hinge.Find("Door leaf");
     if (!leaf) continue;
     var door = hinge.parent.gameObject;
     var behaviour = door.GetComponent<WalkInDoor>();
     if (!behaviour) behaviour = door.AddComponent<WalkInDoor>();
     behaviour.hinge = hinge;
     behaviour.width = leaf.localScale.x + .12f;
     behaviour.height = leaf.localScale.y + .1f;
     var trigger = door.GetComponent<BoxCollider>();
     if (!trigger) trigger = door.AddComponent<BoxCollider>();
     trigger.isTrigger = true;
     trigger.center = Vector3.zero;
     trigger.size = new Vector3(behaviour.width + 2.4f, behaviour.height + 1.4f, 5.2f);
     count++;
    }
    if (count == 0) { Debug.LogError("No baked door hinges found"); return; }
    PrefabUtility.SaveAsPrefabAsset(root, path);
    AssetDatabase.SaveAssets();
    Debug.Log("Configured " + count + " Walk In doors");
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
 }
}
