using System.Collections.Generic;
using CoralBay.WalkIn;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.IslandNavigation.Editor {
 public static class ConfigureIslandAtmosphere {
  const string Base = "Assets/IslandNavigation/Art/";
  [MenuItem("Tools/Coral Bay/Configure Island Atmosphere")]
  public static void Configure() {
   var profilePath = Base + "IslandVolumeProfile.asset";
   if (!AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath)) AssetDatabase.CopyAsset("Assets/Prefab/Resort/Environment/GameObject Profile.asset", profilePath);
   var seaPath = Base + "SeaCaustics.mat";
   if (!AssetDatabase.LoadAssetAtPath<Material>(seaPath)) AssetDatabase.CopyAsset("Assets/Material/Environment/UnderwaterSandCaustics.mat", seaPath);
   var sea = AssetDatabase.LoadAssetAtPath<Material>(seaPath);
   BakePrefab(Base + "IslandEnvironment.prefab", sea, false);
   BakePrefab(Base + "SavedIslandLayout.prefab", sea, true);
   AssetDatabase.SaveAssets();
  }
  static void BakePrefab(string path, Material sea, bool layout) {
   var prefab = PrefabUtility.LoadPrefabContents(path);
   try {
    if (!layout) {
     var atmosphere = prefab.GetComponent<IslandAtmosphere>(); if (!atmosphere) atmosphere = prefab.AddComponent<IslandAtmosphere>();
     atmosphere.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Environment/Seaside_Skybox.mat");
     var volumeTransform = prefab.transform.Find("volume");
     if (!volumeTransform) { volumeTransform = new GameObject("volume").transform; volumeTransform.SetParent(prefab.transform, false); }
     var volume = volumeTransform.GetComponent<Volume>(); if (!volume) volume = volumeTransform.gameObject.AddComponent<Volume>();
     volume.isGlobal = true; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Base + "IslandVolumeProfile.asset");
    }
    var pools = new List<WalkInWater>();
    if (layout) {
     foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) {
      if (t.name == "Pool water") { var water = t.GetComponent<WalkInWater>(); if (!water) water = t.gameObject.AddComponent<WalkInWater>(); pools.Add(water); }
      if (t.name.Contains("悬空网床") && !t.GetComponent<WalkInBounce>()) t.gameObject.AddComponent<WalkInBounce>();
      if (t.name == "WalkIn Slide Path") AddLadderTrigger(t);
     }
    }
    foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true)) {
     if (renderer.name == "Caustics Overlay" || renderer.transform.Find("Caustics Overlay")) continue;
     var filter = renderer.GetComponent<MeshFilter>(); if (!filter || !filter.sharedMesh) continue;
     bool opaque = renderer.sharedMaterials.Length > 0;
     foreach (var material in renderer.sharedMaterials) if (!material || material.renderQueue > 2500 || material == sea) opaque = false;
     if (!opaque) continue;
     float level = -.05f; bool pool = false;
     foreach (var water in pools) {
      var p = water.transform.InverseTransformPoint(renderer.bounds.center);
      if (Mathf.Abs(p.x) < .5f && Mathf.Abs(p.z) < .5f) { level = water.transform.position.y; pool = true; break; }
     }
     if (renderer.bounds.min.y >= level) continue;
     Material overlay = pool ? PoolMaterial(sea, level) : sea;
     var pass = new GameObject("Caustics Overlay", typeof(MeshFilter), typeof(MeshRenderer)); pass.transform.SetParent(renderer.transform, false);
     pass.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
     var target = pass.GetComponent<MeshRenderer>(); var materials = new Material[filter.sharedMesh.subMeshCount];
     for (int i = 0; i < materials.Length; i++) materials[i] = overlay;
     target.sharedMaterials = materials; target.shadowCastingMode = ShadowCastingMode.Off; target.receiveShadows = true;
    }
    PrefabUtility.SaveAsPrefabAsset(prefab, path);
   } finally { PrefabUtility.UnloadPrefabContents(prefab); }
  }
  static Material PoolMaterial(Material sea, float level) {
   var path = Base + "PoolCaustics_" + Mathf.RoundToInt(level * 1000) + ".mat";
   var material = AssetDatabase.LoadAssetAtPath<Material>(path);
   if (!material) { material = new Material(sea); material.name = "Pool Caustics"; material.SetFloat("_WaterLevel", level); material.SetFloat("_SeaCaustics", 0); AssetDatabase.CreateAsset(material, path); }
   return material;
  }
  static void AddLadderTrigger(Transform path) {
   var slide = path.GetComponent<WalkInSlide>(); if (!slide || slide.PointCount < 2 || path.Find("Ladder Interaction")) return;
   var forward = slide.Tangent(0); forward.y = 0; forward.Normalize();
   var triggerObject = new GameObject("Ladder Interaction", typeof(SphereCollider)); triggerObject.transform.SetParent(path, false);
   triggerObject.transform.position = slide.Point(0) - forward * 2 - Vector3.up * 2;
   var trigger = triggerObject.GetComponent<SphereCollider>(); trigger.radius = 2.2f; trigger.isTrigger = true;
  }
 }
}
