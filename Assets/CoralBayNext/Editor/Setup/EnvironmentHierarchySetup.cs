using System;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CoralBayNext.Editor
{
    public static class EnvironmentHierarchySetup
    {
        [MenuItem("Tools/Coral Bay Next/Organize Island Environments")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            var flow = Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            var map = Object.FindFirstObjectByType<IslandMapPanel>(FindObjectsInactive.Include);
            if (!flow || !flow.catalog || !map) throw new InvalidOperationException("请打开已配置的 Arrival 场景。");
            var scene = map.gameObject.scene;
            if (scene.isDirty) throw new InvalidOperationException("场景有未保存的修改，请先保存场景。");
            var paths = flow.catalog.islands.Where(i => i && i.environmentPrefab).Select(i => AssetDatabase.GetAssetPath(i.environmentPrefab)).Distinct().ToArray();
            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("岛屿环境必须是 Prefab 资源。");
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!root.GetComponent<IslandEnvironmentManager>()) root.AddComponent<IslandEnvironmentManager>();
                    var children = root.transform.Cast<Transform>().ToArray();
                    foreach (var child in children)
                    {
                        string category = Category(child.name);
                        if (category == null) continue;
                        var group = root.transform.Find(category);
                        if (!group) { group = new GameObject(category).transform; group.SetParent(root.transform, false); }
                        child.SetParent(group, true);
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            map.siteRanges = new MapRangeCircle[map.siteMarkers.Length];
            for (int i = 0; i < map.siteMarkers.Length; i++)
                if (map.siteMarkers[i]) map.siteRanges[i] = Range(map.siteMarkers[i].transform, 2.5f);
            map.miniSiteRanges = new MapRangeCircle[map.miniSiteMarkers.Length];
            for (int i = 0; i < map.miniSiteMarkers.Length; i++)
                if (map.miniSiteMarkers[i]) map.miniSiteRanges[i] = Range(map.miniSiteMarkers[i].transform, 1.5f);
            EditorUtility.SetDirty(map);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        static MapRangeCircle Range(Transform parent, float thickness)
        {
            var existing = parent.Find("Fish school range");
            return existing && existing.GetComponent<MapRangeCircle>() ? existing.GetComponent<MapRangeCircle>() : IslandNatureSetup.AddRange(parent, thickness);
        }
        static string Category(string name)
        {
            if (name == "Lagoon" || name == "Sea horizon mist" || name == "Shoreline foam" || name == "Water contact foam") return "Water";
            if (name == "Beach island (1)" || name == "TerrainSource") return "Terrain";
            if (name.StartsWith("Shore rock", StringComparison.Ordinal) || name.StartsWith("HardRock_", StringComparison.Ordinal)) return "Rocks";
            if (name == "Island garden" || name.StartsWith("Grass_", StringComparison.Ordinal) || name.StartsWith("Coral_", StringComparison.Ordinal) || name.StartsWith("CactusFlower_", StringComparison.Ordinal)) return "Plants and Coral";
            if (name == "Sun(Clone)" || name == "volume") return "Lighting and Atmosphere";
            return null;
        }
    }
}
