using System;
using UnityEditor;
using UnityEngine;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class PlainHouseBlockSetup
    {
        [MenuItem("Coral Bay Next/Setup/Plain House Block")]
        public static void Install()
        {
            const string sourcePath="Assets/CoralBayNext/Prefabs/HouseBlocks/HippedHouseBlock.prefab";
            const string targetPath="Assets/CoralBayNext/Prefabs/HouseBlocks/PlainHouseBlock.prefab";
            const string definitionPath="Assets/CoralBayNext/Data/house-block-plain.asset";
            var source=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>("Assets/CoralBayNext/Data/house-block-hipped.asset");
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            if(!source||!catalog)throw new InvalidOperationException("Missing house block configuration.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(targetPath);
            if(!prefab)
            {
                var root=PrefabUtility.LoadPrefabContents(sourcePath);
                try{root.name="PlainHouseBlock";var view=root.GetComponent<HouseBlockView>();view.terrace=false;view.flatRoof=true;prefab=PrefabUtility.SaveAsPrefabAsset(root,targetPath);}
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var definition=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>(definitionPath);
            if(!definition){definition=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(definition,definitionPath);}
            definition.id="house-block-plain";definition.displayName="房屋体块·普通平顶";definition.basePrefab=prefab.GetComponent<HouseBlockView>();
            definition.editableEaves=false;definition.adjustmentPanelPrefab=null;definition.defaultEave=0;
            catalog.Register(definition);EditorUtility.SetDirty(definition);EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        }
    }
}
