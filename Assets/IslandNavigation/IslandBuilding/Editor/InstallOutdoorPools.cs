using System;
using System.Collections.Generic;
using System.Linq;
using CoralBay.WalkIn;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoralBay.Building.Editor {
 public static class InstallOutdoorPools {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity", Layout="Assets/IslandNavigation/Art/SavedIslandLayout.prefab", Pool="Assets/IslandNavigation/IslandBuilding/Prefabs/pool.prefab";
  [MenuItem("Tools/Coral Bay/Install Outdoor Pools And Walk In Floating")]
  public static void Install() {
   var scene=SceneManager.GetSceneByPath(ScenePath);if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save the scene first");
   var editor=UnityEngine.Object.FindFirstObjectByType<BuildingEditor>(FindObjectsInactive.Include);if(!editor)throw new InvalidOperationException("Building editor missing");
   for(int i=36;i<=40;i++){
    var path="Assets/IslandNavigation/IslandBuilding/Prefabs/water"+i+".prefab";var prop=PrefabUtility.LoadPrefabContents(path);
    try {GameObjectUtility.RemoveMonoBehavioursWithMissingScript(prop);var floatProp=prop.GetComponent<WalkInFloatingProp>() ?? prop.AddComponent<WalkInFloatingProp>();floatProp.visual=prop.transform.Find("Water Visual");if(!floatProp.visual)throw new InvalidOperationException("Water visual missing: "+path);PrefabUtility.SaveAsPrefabAsset(prop,path);}
    finally{PrefabUtility.UnloadPrefabContents(prop);}
   }
   var root=PrefabUtility.LoadPrefabContents(Layout);
   try {
    var parts=root.GetComponentsInChildren<BuildingHousePart>(true).Where(p=>p.name=="私人泳池").ToArray();if(parts.Length!=6)throw new InvalidOperationException("Expected six original pools: "+parts.Length);
    var template=UnityEngine.Object.Instantiate(parts[0].gameObject);template.name="私人泳池";template.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);template.transform.localScale=Vector3.one;
    var oldPart=template.GetComponent<BuildingHousePart>();if(oldPart)UnityEngine.Object.DestroyImmediate(oldPart);
    var baseItem=template.AddComponent<BuildingItem>();baseItem.kind="pool";baseItem.level=BuildingLevel.Outdoor;
    foreach(var water in template.GetComponentsInChildren<BuildingWaterRegion>(true))water.legacyHousePath="/4/0";
    var prefab=PrefabUtility.SaveAsPrefabAsset(template,Pool);UnityEngine.Object.DestroyImmediate(template);
    foreach(var part in parts) {
     var house=part.GetComponentInParent<BuildingItem>(true);if(!house || house.kind!="house")throw new InvalidOperationException("Pool has no house");
     var setup=house.GetComponent<BuildingHousePoolSetup>() ?? house.gameObject.AddComponent<BuildingHousePoolSetup>();setup.poolPrefab=prefab;setup.localPosition=house.transform.InverseTransformPoint(part.transform.position);setup.localEulerAngles=(Quaternion.Inverse(house.transform.rotation)*part.transform.rotation).eulerAngles;
     foreach(var water in part.GetComponentsInChildren<BuildingWaterRegion>(true)){var t=water.transform;string path="";while(t && t!=house.transform){path="/"+t.GetSiblingIndex()+path;t=t.parent;}if(!t)throw new InvalidOperationException("Pool water parent missing");water.legacyHousePath=path;}
     int index=part.transform.GetSiblingIndex();var placeholder=new GameObject("泳池层级占位");placeholder.transform.SetParent(house.transform,false);placeholder.transform.SetSiblingIndex(index);part.transform.SetParent(root.transform,true);
     var go=part.gameObject;UnityEngine.Object.DestroyImmediate(part);var item=go.AddComponent<BuildingItem>();item.id="original-pool-"+house.id;item.kind="pool";item.ownerId=house.id;item.level=BuildingLevel.Outdoor;item.initiallyInLayout=true;
    }
    PrefabUtility.SaveAsPrefabAsset(root,Layout);
   } finally {PrefabUtility.UnloadPrefabContents(root);}
   var entries=new List<BuildingEditor.CatalogItem>(editor.catalog ?? Array.Empty<BuildingEditor.CatalogItem>());if(!entries.Any(e=>e.kind=="pool"))entries.Add(new BuildingEditor.CatalogItem{kind="pool",prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Pool)});editor.catalog=entries.ToArray();
   EditorUtility.SetDirty(editor);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
 }
}
