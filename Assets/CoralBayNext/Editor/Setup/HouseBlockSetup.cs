using System;
using System.IO;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace CoralBayNext.Editor
{
    public static class HouseBlockSetup
    {
        const string Folder="Assets/CoralBayNext/Prefabs/HouseBlocks";
        [MenuItem("Coral Bay Next/Install Independent House Blocks")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("请先停止运行。");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/CoralBayNext/Scenes/CoralBayNext_Arrival.unity")throw new InvalidOperationException("请打开 CoralBayNext_Arrival 场景。");
            var editor=Object.FindFirstObjectByType<IslandBuildingEditor>(FindObjectsInactive.Include);
            if(!editor)throw new InvalidOperationException("找不到建筑编辑器。");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var original=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/SeaHouse.prefab");
            var wall=original.GetComponentsInChildren<HouseVisualPart>(true).First(p=>p.kind==HouseVisualPartKind.Wall).GetComponent<Renderer>().sharedMaterial;
            var roof=original.GetComponentsInChildren<Transform>(true).First(t=>t.name=="HouseRoof").GetComponentInChildren<Renderer>().sharedMaterial;
            var timber=original.transform.Find("HouseBase").GetComponentInChildren<Renderer>().sharedMaterial;
            var boardwalk=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/BoardwalkBase.prefab");
            var rope=boardwalk?boardwalk.GetComponent<BoardwalkViewCurrent>().ropeMaterial:timber;
            var ui=CreateUI();
            var pitched=CreateBase("HippedHouseBlock",false,wall,roof,timber,rope);
            var terrace=CreateBase("TerraceHouseBlock",true,wall,roof,timber,rope);
            var fixedBlock=CreateFixed(original);
            var definitions=new[]{Definition("house-block-hipped","房屋体块·屋檐顶",pitched,ui,true),Definition("house-block-terrace","房屋体块·顶层露台",terrace,ui,true),Definition("house-block-original","房屋体块·原有屋顶与墙壁",fixedBlock,ui,false)};
            var handler=editor.GetComponent<HouseBlockBuildingHandler>();if(!handler)handler=editor.gameObject.AddComponent<HouseBlockBuildingHandler>();
            if(!editor.houseBlockCatalog)throw new InvalidOperationException("House block catalog is not configured.");
            foreach(var d in definitions){editor.catalog.items.Remove(d);editor.houseBlockCatalog.Register(d);}
            EditorUtility.SetDirty(editor.catalog);EditorUtility.SetDirty(editor.houseBlockCatalog);EditorUtility.SetDirty(handler);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        static HouseBlockDefinition Definition(string id,string label,HouseBlockView prefab,SpecialEditorUIView ui,bool editable)
        {
            string path="Assets/CoralBayNext/Data/"+id+".asset";var d=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>(path);
            if(!d){d=ScriptableObject.CreateInstance<HouseBlockDefinition>();AssetDatabase.CreateAsset(d,path);}
            d.id=id;d.displayName=label;d.itemType="house-block";d.tags=new[]{"house","structure"};d.basePrefab=prefab;d.editorUIPrefab=ui;d.editableEaves=editable;if(editable&&!d.houseAdjustmentPrefab)d.houseAdjustmentPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/HouseBuilding/HouseAdjustControlPoints.prefab").GetComponent<HouseAdjustmentPanel>();d.canCreateDirectly=true;EditorUtility.SetDirty(d);return d;
        }
        static HouseBlockView CreateBase(string label,bool terrace,Material wall,Material roof,Material timber,Material rope)
        {
            string path=Folder+"/"+label+".prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing.GetComponent<HouseBlockView>();
            var go=new GameObject(label);try{var v=go.AddComponent<HouseBlockView>();v.terrace=terrace;v.wallMaterial=wall;v.roofMaterial=roof;v.timberMaterial=timber;v.ropeMaterial=rope;return PrefabUtility.SaveAsPrefabAsset(go,path).GetComponent<HouseBlockView>();}finally{Object.DestroyImmediate(go);}
        }
        static HouseBlockView CreateFixed(GameObject source)
        {
            string path=Folder+"/OriginalHouseBlock.prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing.GetComponent<HouseBlockView>();
            var go=new GameObject("OriginalHouseBlock");
            try
            {
                foreach(string name in new[]{"HouseFloor 0","HouseRoof"})Object.Instantiate(source.GetComponentsInChildren<Transform>(true).First(t=>t.name==name).gameObject,go.transform,false);
                foreach(var part in go.GetComponentsInChildren<HouseVisualPart>(true))
                {
                    if(part.kind==HouseVisualPartKind.Wall&&part.GetComponent<MeshFilter>()&&part.GetComponent<BoxCollider>())
                    {var cut=part.GetComponent<RuntimeCutSurface>();if(!cut)cut=part.gameObject.AddComponent<RuntimeCutSurface>();cut.axis=Mathf.Abs(part.outwardNormal.x)>.5f?CutAxis.X:CutAxis.Z;}
                    Object.DestroyImmediate(part);
                }
                var view=go.AddComponent<HouseBlockView>();view.fixedGeometry=true;return PrefabUtility.SaveAsPrefabAsset(go,path).GetComponent<HouseBlockView>();
            }
            finally{Object.DestroyImmediate(go);}
        }
        static HouseBlockEditorUI CreateUI()
        {
            const string path="Assets/CoralBayNext/Prefabs/UI/house-blockEditorUI.prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing.GetComponent<HouseBlockEditorUI>();
            var go=PrefabUtility.LoadPrefabContents("Assets/CoralBayNext/Prefabs/UI/water-slideEditorUI.prefab");
            try
            {
                var old=go.GetComponent<WaterSlideEditorUI>();var properties=old.properties;var edit=old.editPath;var panel=old.pathPanel;var font=old.pointLabel.font;
                Object.DestroyImmediate(old);var ui=go.AddComponent<HouseBlockEditorUI>();ui.properties=properties;ui.edit=edit;ui.eavePanel=panel;
                edit.GetComponentInChildren<Text>().text="编辑屋檐 / 露台延伸";
                foreach(Transform child in panel.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                Label(panel.transform,font,"拖动前后侧圆点，分别调整延伸",20,35);
                ui.frontValue=Label(panel.transform,font,"前侧延伸",70,28);ui.frontSlider=Slider(panel.transform,110);
                ui.backValue=Label(panel.transform,font,"后侧延伸",155,28);ui.backSlider=Slider(panel.transform,195);
                Label(panel.transform,font,"范围 0–5 米；墙体位置保持不变。",240,40);
                var close=Object.Instantiate(edit,panel.transform,false);close.name="FinishEaves";Rect(close.GetComponent<RectTransform>(),20,300,350,42);close.GetComponentInChildren<Text>().text="完成屋檐编辑";ui.close=close;
                panel.SetActive(false);go.name="House Block Editor UI";return PrefabUtility.SaveAsPrefabAsset(go,path).GetComponent<HouseBlockEditorUI>();
            }
            finally{PrefabUtility.UnloadPrefabContents(go);}
        }
        static void Rect(RectTransform rect,float x,float y,float width,float height){rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
        static Text Label(Transform parent,Font font,string text,float y,float height)
        {
            var go=new GameObject("Label",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text));go.transform.SetParent(parent,false);Rect(go.GetComponent<RectTransform>(),20,y,350,height);var label=go.GetComponent<Text>();label.font=font;label.fontSize=17;label.color=Color.white;label.text=text;label.raycastTarget=false;return label;
        }
        static Slider Slider(Transform parent,float y)
        {
            var go=new GameObject("Eave Slider",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Slider));go.transform.SetParent(parent,false);Rect(go.GetComponent<RectTransform>(),20,y,350,26);go.GetComponent<Image>().color=new Color(.12f,.35f,.4f);
            var handle=new GameObject("Handle",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));handle.transform.SetParent(go.transform,false);var rect=handle.GetComponent<RectTransform>();rect.anchorMin=new Vector2(0,0);rect.anchorMax=new Vector2(0,1);rect.sizeDelta=new Vector2(20,0);handle.GetComponent<Image>().color=new Color(.3f,1,.8f);
            var slider=go.GetComponent<Slider>();slider.minValue=0;slider.maxValue=5;slider.handleRect=rect;slider.targetGraphic=handle.GetComponent<Image>();return slider;
        }
    }
}

