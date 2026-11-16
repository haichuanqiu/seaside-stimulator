using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class HouseUpperFloorSetup
    {
        [MenuItem("Coral Bay Next/Setup/House Upper Floor")]
        public static void Install()
        {
            const string blockPath="Assets/CoralBayNext/Prefabs/HouseBlocks/PlainHouseBlock.prefab";
            var block=PrefabUtility.LoadPrefabContents(blockPath);
            try
            {
                var view=block.GetComponent<HouseBlockView>();var ceiling=block.transform.Find("Room Ceiling");
                if(!view||!view.flatRoof||!ceiling)throw new InvalidOperationException("Plain house ceiling is missing.");
                var position=ceiling.localPosition;position.y=view.wallBase+view.wallHeight-Mathf.Abs(ceiling.localScale.y)*.5f;ceiling.localPosition=position;
                PrefabUtility.SaveAsPrefabAsset(block,blockPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(block);}
            const string editPath="Assets/CoralBayNext/Prefabs/UI/HouseBuilding/HouseEditPanel.prefab";
            var panel=PrefabUtility.LoadPrefabContents(editPath);
            try
            {
                var existing=panel.transform.Find("Stack Floor");
                if(!existing)
                {
                    var template=panel.transform.Find("Adjust Tab");if(!template)throw new InvalidOperationException("House edit button template is missing.");
                    var button=UnityEngine.Object.Instantiate(template.gameObject,panel.transform,false);button.name="Stack Floor";
                    var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(20,-508);rect.sizeDelta=new Vector2(350,34);
                    button.GetComponentInChildren<Text>().text="＋ 向上新增同尺寸楼层";button.GetComponent<Button>().onClick=new Button.ButtonClickedEvent();button.SetActive(false);
                }
                PrefabUtility.SaveAsPrefabAsset(panel,editPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(panel);}
            const string ownerPath="Assets/CoralBayNext/Prefabs/UI/sea-houseEditorUI.prefab";
            var owner=PrefabUtility.LoadPrefabContents(ownerPath);
            try
            {
                var ui=owner.GetComponent<HouseEditorUI>();var button=ui&&ui.replacementPanel?ui.replacementPanel.transform.Find("Stack Floor"):null;
                if(!button)throw new InvalidOperationException("House edit panel did not receive the stack button.");
                ui.stackFloor=button.GetComponent<Button>();EditorUtility.SetDirty(ui);PrefabUtility.SaveAsPrefabAsset(owner,ownerPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(owner);}
            var plain=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>("Assets/CoralBayNext/Data/house-block-plain.asset");
            if(!plain)throw new InvalidOperationException("Plain house block definition is missing.");
            foreach(var guid in AssetDatabase.FindAssets("t:HouseDefinition",new[]{"Assets/CoralBayNext"}))
            {
                var definition=AssetDatabase.LoadAssetAtPath<HouseDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if(definition&&!definition.defaultUpperFloor){definition.defaultUpperFloor=plain;EditorUtility.SetDirty(definition);}
            }
            AssetDatabase.SaveAssets();
        }
    }
}
