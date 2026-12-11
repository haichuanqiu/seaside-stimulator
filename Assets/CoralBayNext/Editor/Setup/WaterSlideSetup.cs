using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Editor
{
    public static class WaterSlideSetup
    {
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>();var editor=flow.islandController.world.buildingEditor;
            const string path="Assets/CoralBayNext/Runtime/SpecialItems/WaterSlide/water-slide.asset";
            var definition=AssetDatabase.LoadAssetAtPath<WaterSlideDefinition>(path);
            if(!definition){definition=ScriptableObject.CreateInstance<WaterSlideDefinition>();AssetDatabase.CreateAsset(definition,path);}
            editor.GetComponent<SlideBuildingHandler>().slideDefinition=definition;
            
            definition.withLanding=true;
            definition.editorUIPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/boardwalkEditorUI.prefab").GetComponent<SpecialEditorUIView>();
            EditorUtility.SetDirty(definition);EditorUtility.SetDirty(editor);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
        }
    }
}
