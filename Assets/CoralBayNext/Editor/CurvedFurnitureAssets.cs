using CoralBayNext.Presentation;
using CoralBayNext.Model.Buildings;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    static class CurvedFurnitureAssets
    {
        const string Root="Assets/CoralBayNext/";
        const string Folder=Root+"Runtime/SpecialItems/CurvedFurniture/";
        static T Load<T>(string path) where T:Object => AssetDatabase.LoadAssetAtPath<T>(path);

        [MenuItem("Coral Bay Next/Art/Bake curved furniture")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var catalog=Load<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
            var wood=Load<Material>(Root+"Art/Materials/Shared/Boardwalk Amber.mat");
            var light=Load<Material>(Root+"Art/Materials/Shared/Boardwalk Honey.mat");
            var ivory=Load<Material>(Root+"Prefabs/HangingChair/Ivory linen.mat");
            Material Fabric(string name,Color tint)
            {
                string path=Folder+name+".mat";
                var existing=Load<Material>(path);
                if(existing)return existing;
                var mat=new Material(ivory){name=name,color=tint};
                mat.SetColor("_BaseColor",tint);
                AssetDatabase.CreateAsset(mat,path);
                return mat;
            }
            var gold=Fabric("Marigold",new Color(.97f,.69f,.2f));
            var sea=Fabric("Lagoon",new Color(.19f,.57f,.61f));
            var sand=Fabric("Sand",new Color(.79f,.67f,.54f));
            void Make(string id,bool sofa,params Material[] materials)
            {
                var path=Folder+id;
                var go=new GameObject(id);
                try
                {
                    var filter=go.AddComponent<MeshFilter>();
                    go.AddComponent<MeshRenderer>().sharedMaterials=materials;
                    var collider=go.AddComponent<MeshCollider>();
                    var furniture=go.AddComponent<CurvedFurniture>();
                    furniture.sofa=sofa;
                    var defaults=new FurniturePathPart();
                    var mesh=Load<Mesh>(path+"-mesh.asset");
                    if(!mesh)
                    {
                        mesh=new Mesh();
                        AssetDatabase.CreateAsset(mesh,path+"-mesh.asset");
                    }
                    furniture.WriteMesh(mesh,defaults.shape,defaults.width);
                    mesh.name=id;
                    mesh.hideFlags=HideFlags.None;
                    EditorUtility.SetDirty(mesh);
                    AssetDatabase.SaveAssetIfDirty(mesh);
                    filter.sharedMesh=collider.sharedMesh=mesh;
                    var prefab=PrefabUtility.SaveAsPrefabAsset(go,path+".prefab");
                    var item=Load<BuildingItemDefinition>(path+".asset");
                    if(!item)
                    {
                        item=ScriptableObject.CreateInstance<BuildingItemDefinition>();
                        item.id=id;
                        item.displayNameKey="item."+id;
                        item.itemType=sofa?"curved-sofa":"curved-table";
                        item.constructionPrice=sofa?150:100;
                        item.tags=new[]{"indoor-furniture","outdoor-furniture",sofa?"sofa":"table"};
                        item.shortcutTags=new[]{"interior","terrace"};
                        var serialized=new SerializedObject(item);
                        var parts=serialized.FindProperty("initialParts");
                        parts.arraySize=1;
                        parts.GetArrayElementAtIndex(0).stringValue="furniture-path";
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        AssetDatabase.CreateAsset(item,path+".asset");
                    }
                    item.prefab=prefab;
                    item.icon=ItemMeshThumbnail.Bake(id,mesh,materials);
                    EditorUtility.SetDirty(item);
                    AssetDatabase.SaveAssetIfDirty(item);
                    catalog.Register(item);
                }
                finally { Object.DestroyImmediate(go); }
            }
            Make("curved-slatted-table",false,wood,light);
            Make("ivory-sofa",true,wood,sand,ivory,gold);
            Make("lagoon-sofa",true,wood,sea,ivory,sea);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
    }
}
