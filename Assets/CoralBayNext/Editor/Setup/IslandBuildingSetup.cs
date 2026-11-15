using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Editor
{
    public static class IslandBuildingSetup
    {
        static Font font;
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>();if(!flow)throw new System.InvalidOperationException("Open Arrival scene first.");
            var world=flow.islandController.world;var editor=world.GetComponent<IslandBuildingEditor>();if(!editor)editor=world.gameObject.AddComponent<IslandBuildingEditor>();world.buildingEditor=editor;
            if(!world.GetComponent<WaterSlidePathEditor>())world.gameObject.AddComponent<WaterSlidePathEditor>();
            if(!world.GetComponent<SlideBuildingHandler>())world.gameObject.AddComponent<SlideBuildingHandler>();
            if(!world.GetComponent<BoardwalkBuildingHandler>())world.gameObject.AddComponent<BoardwalkBuildingHandler>();
            if(!world.GetComponent<HouseBuildingHandler>())world.gameObject.AddComponent<HouseBuildingHandler>();
            const string catalogPath="Assets/CoralBayNext/Data/BuildingItemCatalog.asset";
            var itemCatalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(catalogPath);
            if(!itemCatalog){itemCatalog=ScriptableObject.CreateInstance<BuildingItemCatalog>();AssetDatabase.CreateAsset(itemCatalog,catalogPath);}
            if(itemCatalog.items.Count==0)
            {
                string[] ids={"bed","bed-blue"},names={"双人床","蓝色双人床"},paths={"Assets/CoralBayNext/Prefabs/Bed.prefab","Assets/CoralBayNext/Prefabs/BlueBed.prefab"};
                for(int i=0;i<ids.Length;i++)
                {
                    string assetPath="Assets/CoralBayNext/Data/"+ids[i]+"-item.asset";
                    var definition=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(assetPath);
                    if(!definition){definition=ScriptableObject.CreateInstance<BuildingItemDefinition>();definition.id=ids[i];definition.displayName=names[i];definition.prefab=AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);AssetDatabase.CreateAsset(definition,assetPath);}
                    itemCatalog.items.Add(definition);
                }
                EditorUtility.SetDirty(itemCatalog);
            }
            editor.catalog=itemCatalog;editor.sceneCamera=Camera.main;
            var page=flow.islandPage.transform;var browse=page.Find("Browse section");editor.open=(browse?browse:page).Find("Bottom tools - intentionally unbound/Tool 建造").GetComponent<Button>();
            var existing=page.Find("Build section")??page.Find("Building editor panel");if(existing)Object.DestroyImmediate(existing.gameObject);
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var panel=Box("Build section",page,0,0,1600,900,Color.clear);panel.GetComponent<Image>().raycastTarget=false;editor.panel=panel.gameObject;
            var top=Box("Build header",panel,1040,20,540,54,new Color(.025f,.28f,.32f,.96f));
            editor.undo=Button(top,"撤销",12,7,70,40);editor.redo=Button(top,"重做",90,7,70,40);editor.save=Button(top,"保存",168,7,70,40);editor.reload=Button(top,"重载",246,7,70,40);editor.close=Button(top,"完成编辑",326,7,196,40);
            Label(panel,"建造中",94,28,240,36,18);
            var side=Box("Build categories",panel,28,190,82,330,new Color(.025f,.28f,.32f,.96f));
            editor.categoriesPanel=side.gameObject;
            editor.inventoryToggle=Button(side,"＋",8,8,66,54);
            Button(side,"房屋",8,70,66,54).interactable=false;editor.furnitureCategory=Button(side,"家具",8,132,66,54);
            Button(side,"户外",8,194,66,54).interactable=false;Button(side,"装饰",8,256,66,54).interactable=false;
            var inventory=Box("Item catalog",panel,122,190,260,220,new Color(.025f,.28f,.32f,.96f));editor.inventoryPanel=inventory.gameObject;
            Label(inventory,"可放置物品",16,12,220,30,18);editor.inventoryOptionTemplate=Button(inventory,"双人床",16,52,228,55);inventory.gameObject.SetActive(false);
            var actions=Box("Selection actions",panel,28,300,82,126,new Color(.025f,.28f,.32f,.96f));editor.selectionActions=actions.gameObject;
            editor.replaceToggle=Button(actions,"替换",8,6,66,52);editor.hierarchyToggle=Button(actions,"层级",8,66,66,52);actions.gameObject.SetActive(false);
            var replace=Box("Replacement catalog",panel,122,300,260,170,new Color(.025f,.28f,.32f,.96f));editor.replacePanel=replace.gameObject;
            Label(replace,"同类替换 · 双人床",12,8,238,32,17);editor.replacementOptionTemplate=Button(replace,"原色",12,52,110,64);editor.replacementOptionTemplate.gameObject.SetActive(false);replace.gameObject.SetActive(false);
            var hierarchy=Box("Hierarchy panel",panel,122,190,330,520,new Color(.025f,.28f,.32f,.96f));editor.hierarchyPanel=hierarchy.gameObject;
            Label(hierarchy,"场景层级",14,8,290,35,19);
            var list=Box("Hierarchy rows",hierarchy,10,52,310,450,new Color(0,0,0,0));list.GetComponent<Image>().raycastTarget=false;
            var layout=list.gameObject.AddComponent<VerticalLayoutGroup>();layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandWidth=true;layout.childForceExpandHeight=false;layout.spacing=4;
            var fitter=list.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            editor.hierarchyContent=list;editor.rowTemplate=Button(list,"层级项目",0,0,310,38);var rowSize=editor.rowTemplate.gameObject.AddComponent<LayoutElement>();rowSize.preferredHeight=38;editor.rowTemplate.gameObject.SetActive(false);hierarchy.gameObject.SetActive(false);
            var bottom=Box("Build tools",panel,570,806,410,60,new Color(.025f,.28f,.32f,.96f));Button(bottom,"选择",8,7,120,46);editor.group=Button(bottom,"创建层级",140,7,120,46);editor.ungroup=Button(bottom,"解散层级",272,7,130,46);
            editor.status=Label(panel,"选择左侧分类，放置双人床。",420,750,700,42,16);
            var ordinaryPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/OrdinarySelectionUI.prefab");
            var ordinary=(GameObject)PrefabUtility.InstantiatePrefab(ordinaryPrefab,panel);
            editor.ordinaryProperties=ordinary.GetComponent<BuildingPropertiesUI>();editor.ordinaryProperties.Present(editor);
            ordinary.SetActive(false);panel.gameObject.SetActive(false);
            if(!browse)
            {
                browse=new GameObject("Browse section",typeof(RectTransform)).transform;browse.SetParent(page,false);
                var r=(RectTransform)browse;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=Vector2.zero;r.sizeDelta=new Vector2(1600,900);
                for(int i=page.childCount-1;i>=0;i--){var child=page.GetChild(i);if(child!=browse&&child!=panel)child.SetParent(browse,false);}
            }
            browse.SetAsFirstSibling();
            var navigation=page.GetComponent<IslandUINavigation>();if(!navigation)navigation=page.gameObject.AddComponent<IslandUINavigation>();
            navigation.Configure(new[]{new IslandUINavigation.SectionView{section=IslandUINavigation.Section.Browse,root=browse.gameObject},new IslandUINavigation.SectionView{section=IslandUINavigation.Section.Build,root=panel.gameObject}});
            editor.navigation=navigation;EditorUtility.SetDirty(navigation);
            EditorUtility.SetDirty(world);EditorUtility.SetDirty(editor);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
            WaterSlideSetup.Install();
            BoardwalkSetup.Install();
            HouseSetup.Install();
        }
        static RectTransform Box(string name,Transform parent,float x,float y,float w,float h,Color color){var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);go.GetComponent<Image>().color=color;return r;}
        static Text Label(Transform p,string text,float x,float y,float w,float h,int size){var go=new GameObject("Text",typeof(RectTransform),typeof(Text));go.transform.SetParent(p,false);var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);var t=go.GetComponent<Text>();t.font=font;t.text=text;t.fontSize=size;t.color=Color.white;t.raycastTarget=false;t.alignment=TextAnchor.MiddleLeft;return t;}
        static Button Button(Transform p,string text,float x,float y,float w,float h){var r=Box(text,p,x,y,w,h,new Color(.1f,.43f,.43f));var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();var t=Label(r,text,4,0,w-8,h,15);t.alignment=TextAnchor.MiddleCenter;return b;}
        static InputField Field(Transform p,float x,float y,float w,string value){var r=Box("Input",p,x,y,w,36,new Color(.04f,.17f,.19f));var field=r.gameObject.AddComponent<InputField>();field.targetGraphic=r.GetComponent<Image>();field.textComponent=Label(r,value,6,0,w-12,36,16);field.text=value;return field;}
    }
}
