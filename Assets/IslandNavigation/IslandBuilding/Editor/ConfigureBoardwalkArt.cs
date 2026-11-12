using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CoralBay.Building.Editor {
 public static class ConfigureBoardwalkArt {
  const string Prefab="Assets/IslandNavigation/IslandBuilding/Prefabs/boardwalk.prefab", Rope="Assets/IslandNavigation/IslandBuilding/Prefabs/Boardwalk Rope.mat";
  [MenuItem("Tools/Coral Bay/Configure Boardwalk Art")]
  public static void Configure() {
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode first");
   var materials=new List<Material>();
   foreach(var path in new[]{"Assets/Material/Shared/Boardwalk Honey.mat","Assets/Material/Shared/Boardwalk Amber.mat","Assets/Resources/Resort/Boardwalk Shade 2.mat","Assets/Resources/Resort/Boardwalk Shade 3.mat","Assets/Resources/Resort/Boardwalk Shade 4.mat","Assets/Resources/Resort/Boardwalk Shade 5.mat","Assets/Resources/Resort/Boardwalk Shade 6.mat"}) {
    var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(material)materials.Add(material);
   }
   if(materials.Count==0)throw new InvalidOperationException("No boardwalk materials found");
   var rope=AssetDatabase.LoadAssetAtPath<Material>(Rope);
   if(!rope){var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new InvalidOperationException("URP shader missing");rope=new Material(shader);rope.SetColor("_BaseColor",new Color(.91f,.85f,.68f));rope.SetFloat("_Smoothness",.12f);AssetDatabase.CreateAsset(rope,Rope);}
   var root=PrefabUtility.LoadPrefabContents(Prefab);
   try {var curve=root.GetComponent<BuildingCurve>();if(!curve)throw new InvalidOperationException("Boardwalk prefab missing curve");curve.boardwalkMaterials=materials.ToArray();curve.ropeMaterial=rope;PrefabUtility.SaveAsPrefabAsset(root,Prefab);}
   finally {PrefabUtility.UnloadPrefabContents(root);}
   AssetDatabase.SaveAssets();
  }
 }
}
