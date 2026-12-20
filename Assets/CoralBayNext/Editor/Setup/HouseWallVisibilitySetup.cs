using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class HouseWallVisibilitySetup
    {
        [MenuItem("Coral Bay Next/Setup/House Wall Visibility")]
        public static void Install()
        {
            const string path="Assets/CoralBayNext/Prefabs/UI/sea-houseEditorUI.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var ui=root.GetComponent<HouseEditorUI>();
                if(!ui||!ui.floorBar||!ui.nextFloor)throw new InvalidOperationException("House floor UI is not configured.");
                var found=ui.floorBar.transform.Find("Toggle obstructing walls");
                var button=found?found.GetComponent<Button>():UnityEngine.Object.Instantiate(ui.nextFloor,ui.floorBar.transform,false);
                button.name="Toggle obstructing walls";
                var next=(RectTransform)ui.nextFloor.transform;next.sizeDelta=new Vector2(174,next.sizeDelta.y);
                var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);
                rect.anchoredPosition=new Vector2(442,-6);rect.sizeDelta=new Vector2(168,42);
                var label=button.GetComponentInChildren<Text>();GameLabel.Assign(label,"ui.walls");label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=17;
                label.alignment=TextAnchor.MiddleCenter;var labelRect=label.rectTransform;labelRect.anchorMin=Vector2.zero;labelRect.anchorMax=Vector2.one;labelRect.offsetMin=new Vector2(4,0);labelRect.offsetMax=new Vector2(-4,0);
                button.onClick=new Button.ButtonClickedEvent();button.gameObject.SetActive(false);
                ui.toggleObstructingWalls=button;EditorUtility.SetDirty(ui);PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }
    }
}
