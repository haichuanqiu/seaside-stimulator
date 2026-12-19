using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CoralBayNext.Editor
{
    public static class AnemoneFloorBaker
    {
        const string MeshFolder = "Assets/CoralBayNext/Art/Meshes/Environment/AnemoneFloors";
        const int SwimmerLayer = 2; // Ignore Raycast, shared with WalkInPlayer

        [MenuItem("Tools/Coral Bay Next/烘焙全部海葵碰撞面")]
        public static void BakeAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("请先保存并退出预制体编辑和运行模式。");
            var islands = AssetDatabase.FindAssets("t:ArrivalIslandDefinition")
                .Select(id => AssetDatabase.LoadAssetAtPath<ArrivalIslandDefinition>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(i => i && i.environmentPrefab && i.environmentPrefab.GetComponent<IslandReefGardens>())
                .OrderBy(i => i.islandId, StringComparer.Ordinal).ToArray();
            if (islands.Any(i => string.IsNullOrWhiteSpace(i.islandId)) ||
                islands.Select(i => i.islandId).Distinct().Count() != islands.Length)
                throw new InvalidOperationException("岛屿 ID 不能为空或重复。");
            if (!AssetDatabase.IsValidFolder(MeshFolder))
                AssetDatabase.CreateFolder("Assets/CoralBayNext/Art/Meshes/Environment", "AnemoneFloors");
            foreach (var group in islands.GroupBy(i => i.environmentPrefab))
            {
                var meshes = group.ToDictionary(i => i.islandId, BakeIsland);
                Install(group.Key, meshes);
            }
        }

        static Mesh BakeIsland(ArrivalIslandDefinition island)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                // Never run the sector filter on the contents we save.
                var host = new GameObject("Anemone bake");
                host.SetActive(false);
                SceneManager.MoveGameObjectToScene(host, scene);
                var copy = Object.Instantiate(island.environmentPrefab, host.transform, false);
                var reef = copy.GetComponent<IslandReefGardens>();
                reef.enabled = false;
                host.SetActive(true);
                var grid = reef.SampleAnemoneFloor(island.islandId);
                if (grid.density == null) return null;
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                var remap = new int[grid.floor.Length];
                Array.Fill(remap, -1);
                int Vertex(int index)
                {
                    if (remap[index] >= 0) return remap[index];
                    var point = grid.floor[index] + Vector3.up * Lift(grid.density[index]);
                    remap[index] = vertices.Count;
                    vertices.Add(reef.transform.InverseTransformPoint(point));
                    return remap[index];
                }
                // Use the same wet quads and diagonal as the procedural stems.
                // Adjacent quads share vertices. The perimeter sinks into the sand.
                for (int z = 0; z < grid.height - 1; z++)
                for (int x = 0; x < grid.width - 1; x++)
                {
                    int a = z*grid.width+x, b = a+1, c = a+grid.width, d = c+1;
                    if (!grid.wet[a] || !grid.wet[b] || !grid.wet[c] || !grid.wet[d]) continue;
                    if (Lift(grid.density[a]) <= 0 && Lift(grid.density[b]) <= 0 &&
                        Lift(grid.density[c]) <= 0 && Lift(grid.density[d]) <= 0) continue;
                    triangles.Add(Vertex(a)); triangles.Add(Vertex(c)); triangles.Add(Vertex(b));
                    triangles.Add(Vertex(b)); triangles.Add(Vertex(c)); triangles.Add(Vertex(d));
                }
                if (triangles.Count == 0) return null;
                string path = MeshFolder + "/" + island.islandId + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = !mesh;
                if (create) mesh = new Mesh { name = island.islandId };
                mesh.Clear();
                mesh.indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 :
                    UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                if (create) AssetDatabase.CreateAsset(mesh, path);
                else
                {
                    EditorUtility.SetDirty(mesh);
                    AssetDatabase.SaveAssetIfDirty(mesh);
                }
                return mesh;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static float Lift(byte density)
        {
            // LagoonMeadow.AnemoneGrowth, then BubbleTipAnemone's canopy ramp.
            // Ignore per-stem noise, LOD and sway so swimmers glide over a stable surface.
            float growth = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.52f, .80f, density/255f));
            float canopy = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.44f, 1f, growth));
            float averageHeight = Mathf.Lerp(.29f, .96f, canopy);
            return Mathf.SmoothStep(-.035f, averageHeight/3f, growth/.44f);
        }

        static void Install(GameObject prefab, Dictionary<string, Mesh> meshes)
        {
            // Updating an existing mesh keeps the same asset reference. Don't
            // resave a whole island just because some brush strokes changed.
            bool enabledByDefault = meshes.Count == 1;
            var entries = new SerializedObject(prefab.GetComponent<IslandReefGardens>()).FindProperty("anemoneFloors");
            bool Matches(int index)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                var surface = entry.FindPropertyRelative("surface").objectReferenceValue as MeshCollider;
                return surface && meshes.TryGetValue(entry.FindPropertyRelative("islandId").stringValue, out var mesh)
                    && mesh && surface.sharedMesh == mesh && surface.enabled == enabledByDefault
                    && surface.gameObject.layer == SwimmerLayer && surface.excludeLayers.value == ~(1 << SwimmerLayer);
            }
            if (entries.arraySize == meshes.Values.Count(mesh => mesh) &&
                Enumerable.Range(0, entries.arraySize).All(Matches)) return;

            string path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var data = new SerializedObject(root.GetComponent<IslandReefGardens>());
                var floors = data.FindProperty("anemoneFloors");
                var existing = new Dictionary<string, MeshCollider>();
                for (int i = 0; i < floors.arraySize; i++)
                {
                    var entry = floors.GetArrayElementAtIndex(i);
                    existing[entry.FindPropertyRelative("islandId").stringValue] =
                        entry.FindPropertyRelative("surface").objectReferenceValue as MeshCollider;
                }
                floors.ClearArray();
                foreach (var pair in meshes)
                {
                    if (!pair.Value) continue;
                    if (!existing.Remove(pair.Key, out var surface) || !surface)
                    {
                        var child = new GameObject("Anemone floor - " + pair.Key);
                        child.transform.SetParent(root.transform, false);
                        surface = child.AddComponent<MeshCollider>();
                    }
                    surface.gameObject.layer = SwimmerLayer;
                    surface.excludeLayers = ~(1 << SwimmerLayer);
                    surface.sharedMesh = pair.Value;
                    surface.enabled = enabledByDefault;
                    floors.arraySize++;
                    var entry = floors.GetArrayElementAtIndex(floors.arraySize - 1);
                    entry.FindPropertyRelative("islandId").stringValue = pair.Key;
                    entry.FindPropertyRelative("surface").objectReferenceValue = surface;
                }
                foreach (var stale in existing.Values)
                {
                    if (!stale) continue;
                    var child = stale.gameObject;
                    Object.DestroyImmediate(stale);
                    if (child.transform.parent == root.transform && child.transform.childCount == 0 &&
                        child.GetComponents<Component>().Length == 1) Object.DestroyImmediate(child);
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new InvalidOperationException("无法保存碰撞面 " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
