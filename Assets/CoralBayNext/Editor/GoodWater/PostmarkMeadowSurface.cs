using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GoodWater.Editor
{
    public static class PostmarkMeadowSurface
    {
        const string Folder = "Assets/CoralBayNext/Prefabs/Environments/";
        const string PrefabPath = Folder + "PostmarkEnvironment.prefab";
        const float Footprint = 1.2f;
        const int Resolution = 512;

        [MenuItem("Tools/GoodWater/Rebake Postmark Meadow Surface")]
        public static void Bake()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                var garden = filters.Single(f => f.name == "Island garden");
                var beach = filters.Single(f => f.name == "Beach island (1)");
                var blades = garden.transform.Find("Island Meadow").GetComponent<MeshRenderer>();
                var surface = beach.GetComponent<MeshCollider>();
                if (!surface || surface.sharedMesh != beach.sharedMesh)
                    throw new InvalidOperationException("Postmark beach collider must use the rendered beach mesh.");
                Physics.SyncTransforms();
                var heights = BakeHeights(garden.transform, surface);
                var patch = BakePatch(garden.transform, beach);
                SaveAsset(ref heights, Folder + "Postmark Meadow Surface Height.asset");
                SaveAsset(ref patch, Folder + "Postmark Meadow Ground Mesh.asset");

                garden.sharedMesh = patch;
                // The patch follows the sand triangles with a 2 mm rendering offset.
                // The beach collider underneath owns foot contacts across the whole patch.
                var overlay = garden.transform.Find("Caustics Overlay");
                if (overlay) overlay.GetComponent<MeshFilter>().sharedMesh = patch;
                var material = blades.sharedMaterial;
                material.SetTexture("_MeadowSurfaceY", heights);
                material.EnableKeyword("MEADOW_SURFACE_FIT");
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved) throw new InvalidOperationException("Could not save Postmark meadow.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static Texture2D BakeHeights(Transform garden, MeshCollider surface)
        {
            var heights = new float[Resolution * Resolution];
            float top = surface.bounds.max.y + 2;
            for (int y = 0; y < Resolution; y++)
            for (int x = 0; x < Resolution; x++)
            {
                var local = new Vector3(((x + .5f) / Resolution - .5f) * Footprint, 0,
                    ((y + .5f) / Resolution - .5f) * Footprint);
                var world = garden.TransformPoint(local);
                var ray = new Ray(new Vector3(world.x, top, world.z), Vector3.down);
                if (!surface.Raycast(ray, out var hit, surface.bounds.size.y + 4))
                    throw new InvalidOperationException("Beach mesh does not cover the meadow footprint.");
                heights[y * Resolution + x] = garden.InverseTransformPoint(hit.point).y;
            }
            var texture = new Texture2D(Resolution, Resolution, TextureFormat.RFloat, false, true)
            { name = "Postmark Meadow Surface Height", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(heights, 0);
            texture.Apply(false);
            return texture;
        }

        static Mesh BakePatch(Transform garden, MeshFilter beach)
        {
            // Preserve sand triangulation so the tint cannot bridge a dip between samples.
            var toGarden = garden.worldToLocalMatrix * beach.transform.localToWorldMatrix;
            var points = beach.sharedMesh.vertices.Select(v => toGarden.MultiplyPoint3x4(v)).ToArray();
            var source = beach.sharedMesh.triangles;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < source.Length; i += 3)
            {
                Vector3 a = points[source[i]], b = points[source[i + 1]], c = points[source[i + 2]];
                var lo = Vector3.Min(a, Vector3.Min(b, c));
                var hi = Vector3.Max(a, Vector3.Max(b, c));
                if (lo.x > Footprint/2 || lo.z > Footprint/2 || hi.x < -Footprint/2 || hi.z < -Footprint/2)
                    continue;
                if (Vector3.Cross(b-a,c-a).y <= 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    int index = source[i+j];
                    if (!remap.TryGetValue(index, out int local))
                    {
                        local = vertices.Count;
                        remap.Add(index, local);
                        vertices.Add(points[index] + garden.InverseTransformVector(Vector3.up * .002f));
                    }
                    indices.Add(local);
                }
            }
            var result = new Mesh { name = "Postmark Meadow Ground Mesh" };
            result.SetVertices(vertices);
            result.SetTriangles(indices, 0);
            result.RecalculateNormals();
            return result;
        }

        static void SaveAsset<T>(ref T data, string path) where T : UnityEngine.Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing) { AssetDatabase.CreateAsset(data, path); return; }
            EditorUtility.CopySerialized(data, existing);
            UnityEngine.Object.DestroyImmediate(data);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            data = existing;
        }
    }
}
