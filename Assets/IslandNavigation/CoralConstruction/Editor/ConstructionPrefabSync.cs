using System;
using System.Collections.Generic;
using CoralConstruction.Scene;
using UnityEditor;
using UnityEngine;

namespace CoralConstruction.Editor {
 // Editor-only hot reload; placed scene records still contain only item IDs.
 public sealed class ConstructionPrefabSync : AssetPostprocessor {
  static readonly HashSet<string> pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  static bool queued;
  static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom){
   foreach(var list in new[]{imported,deleted,moved,movedFrom})foreach(var path in list)if(path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase))pending.Add(path);
   if(pending.Count==0 || queued)return;queued=true;EditorApplication.delayCall+=Flush;
  }
  static void Flush(){
   queued=false;var changed=new HashSet<string>(pending,StringComparer.OrdinalIgnoreCase);pending.Clear();
   foreach(var view in Resources.FindObjectsOfTypeAll<ConstructionSceneView>()){
    if(!view || !view.gameObject.scene.IsValid() || !view.Catalog)continue;
    foreach(var item in view.Catalog.Items)if(item && (changed.Contains(AssetDatabase.GetAssetPath(item)) || item.Prefab && changed.Contains(AssetDatabase.GetAssetPath(item.Prefab))))view.RefreshItem(item.Id);
   }
  }
 }
}
