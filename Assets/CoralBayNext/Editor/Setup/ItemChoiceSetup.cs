using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class ItemChoiceSetup
    {
        const string CatalogPath="Assets/CoralBayNext/Data/HouseBlockCatalog.asset";
        const string CardPath="Assets/CoralBayNext/Prefabs/UI/ItemChoiceCard.prefab";
        [MenuItem("Coral Bay Next/Setup/Item Choice Cards")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play mode before installing item cards.");
            var editor=UnityEngine.Object.FindFirstObjectByType<IslandBuildingEditor>(FindObjectsInactive.Include);
            if(!editor)throw new InvalidOperationException("IslandBuildingEditor is not in the open scene.");
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(CatalogPath);
            if(!catalog){catalog=ScriptableObject.CreateInstance<BuildingItemCatalog>();AssetDatabase.CreateAsset(catalog,CatalogPath);}
            for(int i=editor.catalog.items.Count-1;i>=0;i--)
                if(editor.catalog.items[i] is HouseBlockDefinition block){catalog.Register(block);editor.catalog.items.RemoveAt(i);}
            var card=CreateCard();
            var houseBlocks=editor.GetComponent<HouseBlockBuildingHandler>();if(!houseBlocks)throw new InvalidOperationException("House block handler is missing.");houseBlocks.catalog=catalog;EditorUtility.SetDirty(houseBlocks);editor.itemChoicePrefab=card;
            EditorUtility.SetDirty(editor.catalog);EditorUtility.SetDirty(catalog);EditorUtility.SetDirty(editor);
            ConfigureGrid("Assets/CoralBayNext/Prefabs/UI/HouseBuilding/HouseAddPanel.prefab");
            ConfigureGrid("Assets/CoralBayNext/Prefabs/UI/HouseBuilding/HouseReplacementSection.prefab");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(editor.gameObject.scene);EditorSceneManager.SaveScene(editor.gameObject.scene);
        }
        static ItemChoiceCard CreateCard()
        {
            var root=new GameObject("ItemChoiceCard",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button),typeof(ItemChoiceCard));
            var rect=(RectTransform)root.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.sizeDelta=new Vector2(108,112);
            var bg=root.GetComponent<Image>();bg.color=new Color(.055f,.34f,.38f,.95f);
            var button=root.GetComponent<Button>();button.targetGraphic=bg;
            var colors=button.colors;colors.highlightedColor=new Color(.66f,1,.96f);colors.pressedColor=new Color(.30f,.8f,.76f);button.colors=colors;
            var iconObject=new GameObject("Icon",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));iconObject.transform.SetParent(root.transform,false);
            var icon=iconObject.GetComponent<Image>();icon.raycastTarget=false;icon.preserveAspect=true;
            var iconRect=(RectTransform)icon.transform;iconRect.anchorMin=new Vector2(0,0.28f);iconRect.anchorMax=Vector2.one;iconRect.offsetMin=new Vector2(8,2);iconRect.offsetMax=new Vector2(-8,-8);
            var textObject=new GameObject("Name",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));textObject.transform.SetParent(root.transform,false);
            var label=textObject.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=14;label.color=Color.white;label.alignment=TextAnchor.MiddleCenter;label.horizontalOverflow=HorizontalWrapMode.Wrap;label.verticalOverflow=VerticalWrapMode.Truncate;label.raycastTarget=false;
            var labelRect=(RectTransform)label.transform;labelRect.anchorMin=Vector2.zero;labelRect.anchorMax=new Vector2(1,.28f);labelRect.offsetMin=new Vector2(3,1);labelRect.offsetMax=new Vector2(-3,-1);
            root.AddComponent<CatalogCardDrag>().enabled=false;
            var view=root.GetComponent<ItemChoiceCard>();view.button=button;view.icon=icon;view.label=label;root.SetActive(false);
            var saved=PrefabUtility.SaveAsPrefabAsset(root,CardPath).GetComponent<ItemChoiceCard>();UnityEngine.Object.DestroyImmediate(root);return saved;
        }
        static void ConfigureGrid(string path)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var layout=root.GetComponentInChildren<VerticalLayoutGroup>(true);
                var existing=root.GetComponentInChildren<GridLayoutGroup>(true);
                if(!layout&&!existing)throw new InvalidOperationException("Missing choice layout in "+path);
                var content=layout?layout.gameObject:existing.gameObject;
                if(layout)UnityEngine.Object.DestroyImmediate(layout);
                var grid=content.GetComponent<GridLayoutGroup>();if(!grid)grid=content.AddComponent<GridLayoutGroup>();
                grid.cellSize=new Vector2(160,120);grid.spacing=new Vector2(10,12);grid.padding=new RectOffset(8,8,4,4);
                grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=2;grid.childAlignment=TextAnchor.UpperLeft;
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
