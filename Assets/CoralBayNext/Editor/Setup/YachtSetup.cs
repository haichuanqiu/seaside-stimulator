using System;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace CoralBayNext.Editor
{
    public static class YachtSetup
    {
        [MenuItem("Tools/Coral Bay Next/Configure Yacht")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出运行模式。");
            var flow=Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            if(!flow||!flow.islandController||!flow.islandController.world||!flow.islandController.world.buildingEditor)throw new InvalidOperationException("请打开 Arrival 场景。");
            var editor=flow.islandController.world.buildingEditor;var scene=editor.gameObject.scene;
            if(scene.isDirty)throw new InvalidOperationException("请先保存场景修改。");
            const string uiPath="Assets/CoralBayNext/Prefabs/UI/yachtEditorUI.prefab";
            if(!AssetDatabase.LoadAssetAtPath<GameObject>(uiPath))
                YachtUISetup.Create(uiPath);
            const string definitionPath="Assets/CoralBayNext/Runtime/SpecialItems/YachtMarina/yacht-marina.asset";
            var definition=AssetDatabase.LoadAssetAtPath<YachtDefinition>(definitionPath);
            if(!definition){definition=ScriptableObject.CreateInstance<YachtDefinition>();definition.id="yacht-marina";definition.displayNameKey="item."+definition.id;definition.constructionPrice=1000;definition.tags=new[]{"water-surface"};AssetDatabase.CreateAsset(definition,definitionPath);}
            definition.marinaPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/Yacht/游艇码头.prefab");
            definition.vesselPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/Yacht/珊瑚号双体帆船.prefab");
            definition.editorUIPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(uiPath).GetComponent<YachtEditorUI>();
            if(!definition.marinaPrefab||!definition.vesselPrefab)throw new InvalidOperationException("找不到帆船或码头 Prefab。");
            var handler=editor.GetComponent<YachtBuildingHandler>();if(!handler)handler=editor.gameObject.AddComponent<YachtBuildingHandler>();handler.definition=definition;
            if(!editor.GetComponent<YachtRouteEditor>())editor.gameObject.AddComponent<YachtRouteEditor>();
            editor.catalog.Register(definition);EditorUtility.SetDirty(definition);EditorUtility.SetDirty(handler);EditorUtility.SetDirty(editor.catalog);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
}
