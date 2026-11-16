using System;
using UnityEditor;
using UnityEngine;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class AdditionalHouseBlockSetup
    {
        [MenuItem("Coral Bay Next/Setup/Additional House Blocks")]
        public static void Install()
        {
            var source=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>("Assets/CoralBayNext/Data/house-block-hipped.asset");
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            if(!source||!catalog)throw new InvalidOperationException("Missing house block configuration.");
            Create(source,catalog,"house-block-gable","房屋体块·双坡屋顶","GableHouseBlock",HouseRoofShape.Gable,false);
            Create(source,catalog,"house-block-pyramid","房屋体块·锥形屋顶","PyramidHouseBlock",HouseRoofShape.Pyramid,false);
            Create(source,catalog,"house-block-pavilion","房屋体块·无墙凉亭","PavilionHouseBlock",HouseRoofShape.Pyramid,true);
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        }
        static void Create(HouseBlockDefinition source,BuildingItemCatalog catalog,string id,string label,string name,HouseRoofShape shape,bool pavilion)
        {
            const string original="Assets/CoralBayNext/Prefabs/HouseBlocks/HippedHouseBlock.prefab";
            string prefabPath="Assets/CoralBayNext/Prefabs/HouseBlocks/"+name+".prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if(!prefab)
            {
                var root=PrefabUtility.LoadPrefabContents(original);
                try
                {
                    root.name=name;var view=root.GetComponent<HouseBlockView>();view.terrace=false;view.flatRoof=false;view.openPavilion=pavilion;view.roofShape=shape;
                    if(pavilion){var ceiling=root.transform.Find("Room Ceiling");if(ceiling)UnityEngine.Object.DestroyImmediate(ceiling.gameObject);}
                    prefab=PrefabUtility.SaveAsPrefabAsset(root,prefabPath);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            string path="Assets/CoralBayNext/Data/"+id+".asset";
            var definition=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>(path);
            if(!definition){definition=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(definition,path);}
            definition.id=id;definition.displayName=label;definition.basePrefab=prefab.GetComponent<HouseBlockView>();definition.canCreateDirectly=true;
            catalog.Register(definition);EditorUtility.SetDirty(definition);
        }
    }
}
