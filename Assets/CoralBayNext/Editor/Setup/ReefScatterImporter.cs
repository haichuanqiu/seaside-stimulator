using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Editor
{
    [ScriptedImporter(4, "reefscatter")]
    public sealed class ReefScatterImporter : ScriptedImporter
    {
        [Serializable]
        public class Placement
        {
            public string mesh;
            public Vector3 offset;
            public Quaternion rotation;
            public float scale;
        }

        [Serializable]
        public class Tile
        {
            public string region;
            public string name;
            public Vector3 origin;
            public Placement[] heads;
            public Placement[] singles;
        }

        [Serializable]
        public class Layout
        {
            public string bankGuid;
            public string materialGuid;
            public Tile[] tiles;
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(context.assetPath));
            string bank = AssetDatabase.GUIDToAssetPath(layout.bankGuid);
            string materialPath = AssetDatabase.GUIDToAssetPath(layout.materialGuid);
            context.DependsOnArtifact(bank);
            context.DependsOnSourceAsset(materialPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            var meshes = AssetDatabase.LoadAllAssetsAtPath(bank).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            meshes["Outcrop 01 LOD0"] = AssetDatabase.LoadAssetAtPath<Mesh>(bank);
            var root = new GameObject("Crescent reef slopes");
            context.AddObjectToAsset("root", root);
            context.SetMainObject(root);
            foreach (var region in layout.tiles.GroupBy(tile => tile.region))
            {
                var sector = Child(root.transform, region.Key);
                foreach (var tile in region)
                {
                    var patch = Child(sector.transform, tile.name);
                    patch.transform.localPosition = tile.origin;
                    if (tile.heads.Length > 0)
                    {
                        var ledge = Child(patch.transform, "Reef heads");
                        var levels = new LOD[2];
                        for (int lod = 0; lod < levels.Length; lod++)
                        {
                            var renderers = new Renderer[tile.heads.Length];
                            for (int i = 0; i < renderers.Length; i++)
                            {
                                var head = tile.heads[i];
                                var go = Child(ledge.transform, head.mesh + " LOD" + lod);
                                go.transform.SetLocalPositionAndRotation(head.offset, head.rotation);
                                go.transform.localScale = Vector3.one * head.scale;
                                renderers[i] = Render(go, meshes[head.mesh + " LOD" + lod], material);
                            }
                            var ledgeBounds = renderers[0].bounds;
                            foreach (var headRenderer in renderers) ledgeBounds.Encapsulate(headRenderer.bounds);
                            float ledgeSize = Mathf.Max(ledgeBounds.size.x, ledgeBounds.size.y, ledgeBounds.size.z);
                            float threshold = lod == 0 ? Mathf.Clamp(ledgeSize / 30, .05f, .70f)
                                : Mathf.Clamp(ledgeSize / 420, .006f, .15f);
                            levels[lod] = new LOD(threshold, renderers);
                        }
                        SetLevels(ledge, levels);
                    }
                    if (tile.singles.Length == 0) continue;
                    // Each colony sits on its own sampled point. Nearby colonies share one draw.
                    var instances = tile.singles.Select(p => new CombineInstance
                    {
                        mesh = meshes[p.mesh],
                        transform = Matrix4x4.TRS(p.offset, p.rotation, Vector3.one * p.scale)
                    }).ToArray();
                    bool hasStones = tile.singles.Any(p => p.mesh.StartsWith("Lagoon stone ", StringComparison.Ordinal));
                    string detailName = hasStones ? "Corals and rubble" : "Individual corals";
                    var combined = new Mesh { name = tile.name + " " + detailName };
                    if (instances.Sum(i => i.mesh.vertexCount) > 65535) combined.indexFormat = IndexFormat.UInt32;
                    combined.CombineMeshes(instances, true, true);
                    combined.RecalculateBounds();
                    var bounds = combined.bounds;
                    bounds.Expand(.17f);
                    combined.bounds = bounds;
                    context.AddObjectToAsset(region.Key + "/" + tile.name, combined);
                    var singles = Child(patch.transform, detailName);
                    var renderer = Render(singles, combined, material);
                    float span = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    float visibleDistance = hasStones ? 160f : 80f;
                    SetLevels(singles, new[]{new LOD(Mathf.Clamp(span / visibleDistance, .008f, .55f), new Renderer[]{renderer})});
                }
            }
        }

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        static MeshRenderer Render(GameObject go, Mesh mesh, Material material)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        static void SetLevels(GameObject go, LOD[] levels)
        {
            var group = go.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            for (int i = 0; i < levels.Length; i++) levels[i].fadeTransitionWidth = .22f;
            group.SetLODs(levels);
            group.RecalculateBounds();
        }
    }
}
