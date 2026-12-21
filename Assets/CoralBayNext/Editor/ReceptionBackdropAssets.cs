using System.Collections.Generic;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    public static class ReceptionBackdropAssets
    {
        const string Root = "Assets/CoralBayNext/";
        const string Folder = Root + "Runtime/SpecialItems/ReceptionBackdrop";
        const string Id = "reception-backdrop";
        const string Path = Folder + "/" + Id;
        static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        // Extrude rounded rectangles along Z. Both faces are finished for island counters.
        static void Build(Mesh mesh)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector3>();
            var groups = new[] { new List<int>(), new List<int>(), new List<int>() };
            void Panel(int material, float x, float y, float width, float height, float depth, float radius)
            {
                var indices = groups[material];
                int start = vertices.Count;
                void Add(Vector3 v)
                {
                    vertices.Add(v);
                    // MetricTimber expects length across the first UV axis and a grain seed in Z.
                    float seed = 1 + start % 37;
                    uv.Add(width < height ? new Vector3(v.y,v.x,seed) : new Vector3(v.x,v.y,seed));
                }
                const int steps = 4;
                const int count = 4 * (steps + 1);
                for (int corner = 0; corner < 4; corner++)
                {
                    float cx = x + (corner == 0 || corner == 3 ? 1 : -1) * (width * .5f - radius);
                    float cy = y + (corner < 2 ? 1 : -1) * (height * .5f - radius);
                    for (int k = 0; k <= steps; k++)
                    {
                        float angle = (corner + (float)k / steps) * Mathf.PI * .5f;
                        var p = new Vector3(cx + radius * Mathf.Cos(angle), cy + radius * Mathf.Sin(angle), depth * .5f);
                        Add(p);
                        Add(new Vector3(p.x, p.y, -p.z));
                    }
                }
                int center = vertices.Count;
                Add(new Vector3(x,y,depth * .5f));
                Add(new Vector3(x,y,-depth * .5f));
                for (int i = 0; i < count; i++)
                {
                    int a = start + 2*i, b = start + 2*((i+1)%count);
                    indices.AddRange(new[]{center,a,b,center+1,b+1,a+1});
                    int s = vertices.Count;
                    Add(vertices[a]); Add(vertices[a+1]); Add(vertices[b+1]); Add(vertices[b]);
                    indices.AddRange(new[]{s,s+1,s+2,s,s+2,s+3});
                }
            }

            Panel(0,0,1.20f,2.98f,2.28f,.10f,.045f);
            Panel(0,0,.09f,4,.18f,.24f,.018f);
            Panel(1,0,.19f,3.96f,.035f,.215f,.009f);
            Panel(0,0,2.34f,4,.12f,.24f,.02f);
            Panel(1,0,2.267f,3.96f,.032f,.215f,.008f);
            Panel(1,0,1.23f,2.93f,1.99f,.143f,.21f);
            Panel(2,0,1.23f,2.86f,1.92f,.16f,.18f);
            foreach (int sign in new[]{-1,1})
            {
                Panel(0,sign*1.94f,1.23f,.12f,2.12f,.22f,.014f);
                for (int i=0;i<5;i++)
                    Panel(1,sign*(1.525f+i*.078f),1.23f,.045f,2.06f,.19f,.008f);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            // Disable the plank-edge mask on continuous frame pieces.
            mesh.SetUVs(3,new Vector2[vertices.Count]);
            mesh.subMeshCount = groups.Length;
            for (int i=0;i<groups.Length;i++) mesh.SetTriangles(groups[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        [MenuItem("Coral Bay Next/Art/Bake reception backdrop")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Root+"Runtime/SpecialItems","ReceptionBackdrop");
            var mesh = Load<Mesh>(Path+"-mesh.asset");
            if (!mesh)
            {
                mesh = new Mesh {name=Id};
                AssetDatabase.CreateAsset(mesh,Path+"-mesh.asset");
            }
            Build(mesh);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            var materials = new[] {
                Load<Material>(Root+"Art/Materials/Shared/Boardwalk Amber.mat"),
                Load<Material>(Root+"Art/Materials/Shared/Boardwalk Honey.mat"),
                Load<Material>(Root+"Prefabs/HangingChair/Ivory linen.mat")
            };
            var go = new GameObject(Id);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                var box = go.AddComponent<BoxCollider>();
                box.center = mesh.bounds.center;
                box.size = mesh.bounds.size;
                var prefab = PrefabUtility.SaveAsPrefabAsset(go,Path+".prefab");
                var item = Load<BuildingItemDefinition>(Path+".asset");
                if (!item)
                {
                    item = ScriptableObject.CreateInstance<BuildingItemDefinition>();
                    item.id = Id;
                    item.displayNameKey = "item."+Id;
                    item.itemType = "backdrop";
                    item.constructionPrice = 100;
                    item.tags = new[]{"indoor-furniture","outdoor-furniture"};
                    item.shortcutTags = new[]{"interior","terrace"};
                    var serialized = new SerializedObject(item);
                    var parts = serialized.FindProperty("initialParts");
                    parts.arraySize = 1;
                    parts.GetArrayElementAtIndex(0).stringValue = "volume-handles";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.CreateAsset(item,Path+".asset");
                }
                item.prefab = prefab;
                var asyncShaders = ShaderUtil.allowAsyncCompilation;
                try
                {
                    ShaderUtil.allowAsyncCompilation = false;
                    item.icon = ItemMeshThumbnail.Bake(Id,mesh,materials);
                }
                finally { ShaderUtil.allowAsyncCompilation = asyncShaders; }
                EditorUtility.SetDirty(item);
                AssetDatabase.SaveAssetIfDirty(item);
                var catalog = Load<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
                catalog.Register(item);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
