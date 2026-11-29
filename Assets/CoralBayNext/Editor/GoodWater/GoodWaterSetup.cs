using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GoodWater.Editor
{
    public static class GoodWaterSetup
    {
        public const string Folder = "Assets/scenePreview/new water";
        public const string PrefabPath = Folder + "/IslandEnvironment goodwater.prefab";
        public const string ScenePath = Folder + "/IslandEnvironment goodwater.unity";
        public const string PlayerPath = Folder + "/Beach Player.prefab";

        [MenuItem("Tools/Good Water/Create isolated preview")]
        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Goodwater already exists. Open the existing scene; this command never overwrites it.");
            var shader = Shader.Find("GoodWater/Physical Lagoon");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Compile the GoodWater shader first.");
            var material = new Material(shader) { name = "GoodWater Lagoon" };
            material.SetTexture("_Spectrum", GoodWaterSpectrum.Build());
            AssetDatabase.CreateAsset(material, Folder + "/GoodWater Lagoon.mat");
            var mesh = BuildMesh();
            AssetDatabase.CreateAsset(mesh, Folder + "/GoodWater Ocean Grid.asset");
            var sand = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/GoodWater Pale Sand.mat");
            if (!sand)
            {
                sand = new Material(Shader.Find("GoodWater/Sandy Seabed")) { name = "GoodWater Pale Sand" };
                AssetDatabase.CreateAsset(sand, Folder + "/GoodWater Pale Sand.mat");
            }
            AssetDatabase.CopyAsset("Assets/scenePreview/IslandEnvironment/IslandEnvironment.prefab", PrefabPath);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            Material sky = null;
            try
            {
                root.name = "IslandEnvironment goodwater";
                var old = root.transform.Find("Water");
                if (!old) throw new InvalidOperationException("Expected Water group is missing.");
                UnityEngine.Object.DestroyImmediate(old.gameObject);
                // Old transparent caustics render after water and are superseded by the new surface.
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Caustics Overlay") t.gameObject.SetActive(false);
                foreach (var terrainRenderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = terrainRenderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] && materials[i].shader.name == "Seaside/Low Poly Seabed Vertex Color")
                        { materials[i] = sand; changed = true; }
                    if (changed) terrainRenderer.sharedMaterials = materials;
                }
                foreach (var c in root.GetComponents<MonoBehaviour>())
                {
                    if (!c || c.GetType().Name != "IslandAtmosphere") continue;
                    var serialized = new SerializedObject(c);
                    var property = serialized.FindProperty("skybox");
                    var original = property.objectReferenceValue as Material;
                    if (original)
                    {
                        sky = new Material(original) { name = "GoodWater Sky" };
                        AssetDatabase.CreateAsset(sky, Folder + "/GoodWater Sky.mat");
                        property.objectReferenceValue = sky;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                var water = new GameObject("GoodWater Ocean") { layer = 4 };
                water.transform.SetParent(root.transform, false);
                water.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = water.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                var waterSurface = water.AddComponent<GoodWaterSurface>();
                waterSurface.shoreElevations = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Lagoon shore elevations.asset");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            // Additively create/save the preview, preserving the user's open scene and unsaved work.
            var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            var previewIsland = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            var previewWater = previewIsland.GetComponentInChildren<GoodWaterSurface>();
            previewWater.gameObject.AddComponent<BlueBayRenderQualityManager>().renderBudget = .5f;
            previewWater.strandedFoamLifetime = 1.7f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(previewWater);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.62f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.43f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.22f, 0.25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00015f;
            RenderSettings.fogColor = new Color(0.57f, 0.75f, 0.83f);
            var sun = new GameObject("GoodWater Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.83f);
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52, -28, 0);
            RenderSettings.sun = sun;
            var camera = new GameObject("GoodWater Preview Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(45, 30, -47);
            camera.transform.LookAt(new Vector3(0, -1, 12));
            camera.fieldOfView = 52;
            camera.nearClipPlane = 0.15f;
            camera.farClipPlane = 20000;
            camera.allowHDR = true;
            camera.clearFlags = CameraClearFlags.Skybox;
            var data = camera.GetUniversalAdditionalCameraData();
            data.requiresColorOption = CameraOverrideOption.On;
            data.requiresDepthOption = CameraOverrideOption.On;
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camera.gameObject.AddComponent<AudioListener>();
            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath), scene);
            player.transform.SetPositionAndRotation(new Vector3(-20f, 0.9f, 27f), Quaternion.Euler(0, -90f, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
            AssetDatabase.SaveAssets();
            Debug.Log("Created isolated goodwater prefab and preview: " + ScenePath);
        }

        internal static Mesh BuildMesh(Mesh mesh = null)
        {
            var axis = GoodWaterGrid.Axis;
            int count = axis.Length;
            var vertices = new Vector3[count * count];
            var triangles = new int[(count - 1) * (count - 1) * 6];
            for (int z = 0; z < count; z++)
                for (int x = 0; x < count; x++) vertices[z * count + x] = new Vector3(axis[x], 0, axis[z]);
            int t = 0;
            for (int z = 0; z < count - 1; z++) for (int x = 0; x < count - 1; x++)
            {
                int a = z * count + x;
                triangles[t++] = a; triangles[t++] = a + count; triangles[t++] = a + 1;
                triangles[t++] = a + 1; triangles[t++] = a + count; triangles[t++] = a + count + 1;
            }
            if (!mesh) mesh = new Mesh { name = "GoodWater Ocean Grid" };
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(24002, 12, 24002));
            mesh.UploadMeshData(false);
            return mesh;
        }

        [MenuItem("Tools/Good Water/Open preview")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
