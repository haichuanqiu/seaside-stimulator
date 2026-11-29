using System;
using System.IO;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Editor
{
    public static class BoardwalkSetup
    {
        public static void Install()
        {
            var flow=UnityEngine.Object.FindFirstObjectByType<ArrivalFlow>();if(!flow)throw new InvalidOperationException("请打开 Arrival 场景。");var editor=flow.islandController.world.buildingEditor;
            var slide=editor.GetComponent<SlideBuildingHandler>().slideDefinition;slide.basePrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/WaterSlideBase.prefab").GetComponent<WaterSlideView>();EditorUtility.SetDirty(slide);
            const string path="Assets/CoralBayNext/Runtime/SpecialItems/Boardwalk/boardwalk.asset";var definition=AssetDatabase.LoadAssetAtPath<BoardwalkDefinition>(path);
            if(!definition){definition=ScriptableObject.CreateInstance<BoardwalkDefinition>();AssetDatabase.CreateAsset(definition,path);}
            definition.basePrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/BoardwalkBase.prefab").GetComponent<BoardwalkViewCurrent>();EditorUtility.SetDirty(definition);editor.catalog.Register(definition);EditorUtility.SetDirty(editor.catalog);editor.GetComponent<BoardwalkBuildingHandler>().boardwalkDefinition=definition;
            var pathEditor=editor.GetComponent<BoardwalkPathEditor>();if(!pathEditor)pathEditor=editor.gameObject.AddComponent<BoardwalkPathEditor>();pathEditor.owner=editor;editor.GetComponent<BoardwalkBuildingHandler>().boardwalkEditor=pathEditor;EditorUtility.SetDirty(pathEditor);
            definition.editorUIPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/boardwalkEditorUI.prefab").GetComponent<SpecialEditorUIView>();
            EditorUtility.SetDirty(definition);EditorUtility.SetDirty(editor);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
        }
    }
}
