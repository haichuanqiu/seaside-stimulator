using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace CoralBayNext.Editor
{
    public static class ConstructionListSetup
    {
        static readonly Color Panel=new Color(.025f,.29f,.33f,.97f),Card=new Color(.05f,.39f,.41f,.96f),Accent=new Color(.12f,.74f,.68f,1),White=new Color(.93f,.98f,.97f,1);
        static Font font;
        [MenuItem("Tools/Coral Bay Next/Configure Construction List")]
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            if(!flow||!flow.globalEconomy||!flow.islandWorld||!flow.islandWorld.buildingEditor)throw new System.InvalidOperationException("请先配置岛屿和经济管理器。");
            var editor=flow.islandWorld.buildingEditor;editor.globalEconomy=flow.globalEconomy;EditorUtility.SetDirty(editor);
            var browse=flow.islandPage.transform.Find("Browse section");if(!browse)throw new System.InvalidOperationException("找不到岛屿浏览界面。");
            var old=browse.Find("Construction List");if(old)Object.DestroyImmediate(old.gameObject);
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=Box("Construction List",browse,0,0,1600,900,Color.clear,false);var manager=root.gameObject.AddComponent<ConstructionListPanel>();
            manager.globalEconomy=flow.globalEconomy;manager.buildings=editor;manager.islands=flow.catalog;
            manager.open=Button(root,"Open",1500,145,78,90,"清单\n待建",19,Card);
            var test=Button(root,"Test Add 1000",1500,245,78,75,"+1000\n测试",16,Card);test.gameObject.AddComponent<ConstructionTestMoneyButton>().globalEconomy=flow.globalEconomy;
            var body=Box("Panel",root,895,108,590,590,Panel,true);manager.panel=body.gameObject;
            Label(body,"待建清单",28,18,360,42,27,White);manager.close=Button(body,"Close",526,12,48,48,"×",30,Color.clear);
            manager.pause=Button(body,"Pause Construction",385,16,120,43,"暂停建造",17,Card);manager.pauseLabel=manager.pause.GetComponentInChildren<Text>();
            manager.count=Label(body,"待建 0 项",30,66,480,30,17,new Color(.61f,.86f,.84f));
            var line=Box("Line",body,20,104,550,2,new Color(.28f,.61f,.60f),false);
            var viewport=Box("Viewport",body,20,120,550,440,new Color(0,0,0,0),true);viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.horizontal=false;scroll.scrollSensitivity=35;scroll.movementType=ScrollRect.MovementType.Clamped;
            var content=Box("Content",viewport,0,0,550,0,Color.clear,false);content.anchorMin=new Vector2(0,1);content.anchorMax=new Vector2(1,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;content.sizeDelta=Vector2.zero;
            var layout=content.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=10;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;
            var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=content;manager.content=content;
            var row=Box("Row template",content,0,0,550,100,Card,true);var size=row.gameObject.AddComponent<LayoutElement>();size.preferredHeight=100;
            var view=row.gameObject.AddComponent<ConstructionListRow>();var thumb=Box("Thumbnail",row,10,9,115,82,new Color(.10f,.57f,.58f),false);var image=Box("Icon",thumb,0,0,115,82,Color.white,false);view.icon=image.GetComponent<Image>();view.icon.preserveAspect=true;var fallback=Label(thumb,"建",0,0,115,82,28,new Color(.74f,.95f,.91f));fallback.alignment=TextAnchor.MiddleCenter;view.iconFallback=fallback.gameObject;
            view.title=Label(row,"建筑",145,12,300,34,21,White);view.detail=Label(row,"岛屿 · 排队中",145,53,300,30,16,new Color(.68f,.88f,.85f));view.price=Label(row,"0",444,29,90,34,20,White);view.price.alignment=TextAnchor.MiddleRight;manager.rowTemplate=view;row.gameObject.SetActive(false);
            var empty=Label(body,"暂无待建建筑\n\n保存建筑后，余额不足的项目会出现在这里。",55,245,480,95,19,new Color(.70f,.86f,.84f));empty.alignment=TextAnchor.MiddleCenter;manager.empty=empty.gameObject;
            Label(body,"队首资金足够时自动建成",28,560,500,24,15,new Color(.60f,.83f,.81f));body.gameObject.SetActive(false);
            var oldBudget=editor.panel.transform.Find("Construction budget");if(oldBudget)Object.DestroyImmediate(oldBudget.gameObject);
            var budget=Box("Construction budget",editor.panel.transform,245,20,755,48,Panel,false);
            editor.constructionBudget=Label(budget,"0  − 0 = 0",14,0,727,48,19,White);
            EditorUtility.SetDirty(editor);EditorUtility.SetDirty(flow);EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);EditorSceneManager.SaveScene(flow.gameObject.scene);
        }
        public static void SetInitialPrices()
        {
            foreach(var guid in AssetDatabase.FindAssets("t:BuildingDefinition"))
            {
                var definition=AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));if(!definition)continue;
                definition.constructionPrice=definition is HouseDefinition?5000:definition is BoardwalkDefinition||definition is WaterSlideDefinition?800:definition is HouseBlockDefinition?0:100;
                EditorUtility.SetDirty(definition);
            }
            AssetDatabase.SaveAssets();
        }
        public static void SetHouseGroupPrices()
        {
            foreach(var guid in AssetDatabase.FindAssets("t:BuildingDefinition"))
            {
                var definition=AssetDatabase.LoadAssetAtPath<BuildingDefinition>(AssetDatabase.GUIDToAssetPath(guid));if(!definition)continue;
                if(definition is HouseDefinition)definition.constructionPrice=100;
                else if(definition is HouseBlockDefinition||definition.id=="sea-platform")definition.constructionPrice=50;
                else continue;
                EditorUtility.SetDirty(definition);
            }
            AssetDatabase.SaveAssets();
        }
        static RectTransform Box(string name,Transform parent,float x,float y,float w,float h,Color color,bool raycast)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);var image=go.GetComponent<Image>();image.color=color;image.raycastTarget=raycast;return rect;
        }
        static Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color color)
        {
            var go=new GameObject("Text",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);var text=go.GetComponent<Text>();text.font=font;text.text=value;text.fontSize=size;text.color=color;text.alignment=TextAnchor.MiddleLeft;text.raycastTarget=false;return text;
        }
        static Button Button(Transform parent,string name,float x,float y,float w,float h,string caption,int size,Color color)
        {
            var rect=Box(name,parent,x,y,w,h,color,true);var button=rect.gameObject.AddComponent<Button>();var label=Label(rect,caption,0,0,w,h,size,White);label.alignment=TextAnchor.MiddleCenter;return button;
        }
    }
}
