using System;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CoralBayNext.Editor
{
    public static class IslandNatureSetup
    {
        static readonly Color Dark=new Color(.025f,.25f,.30f,.97f),Card=new Color(.05f,.38f,.41f,.98f),White=new Color(.94f,.99f,.98f,1);
        static Font font;
        [MenuItem("Tools/Coral Bay Next/Configure Island Nature")]
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            if(!flow||!flow.islandController||!flow.islandController.islandScope||!flow.catalog)throw new InvalidOperationException("请先配置岛屿管理器。");
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var islandManagers=GameObject.Find("Island Managers");if(!islandManagers)throw new InvalidOperationException("找不到岛屿管理器对象。");
            var natureObject=Child(islandManagers.transform,"Nature Manager");var nature=GetOrAdd<IslandNatureManager>(natureObject);nature.islands=flow.islandController;flow.islandController.islandScope.nature=nature;
            int fishLayer=EnsureFishLayer();
            var cameraObject=Child(islandManagers.transform,"Island Map Camera");var mapCamera=GetOrAdd<Camera>(cameraObject);mapCamera.enabled=false;mapCamera.clearFlags=CameraClearFlags.SolidColor;mapCamera.backgroundColor=new Color(.03f,.32f,.42f);mapCamera.orthographic=true;mapCamera.cullingMask=~(1<<fishLayer);
            var walkMode=Object.FindFirstObjectByType<IslandWalkMode>(FindObjectsInactive.Include);if(walkMode&&walkMode.sceneCamera){walkMode.sceneCamera.cullingMask|=1<<fishLayer;EditorUtility.SetDirty(walkMode.sceneCamera);}
            var old=flow.islandPage.transform.Find("Island Map Controller");if(old)Object.DestroyImmediate(old.gameObject);
            var root=Rect("Island Map Controller",flow.islandPage.transform,0,0,1600,900);var map=root.gameObject.AddComponent<IslandMapPanel>();map.islands=flow.islandController;map.nature=nature;map.mapCamera=mapCamera;map.navigation=flow.islandPage.GetComponent<IslandUINavigation>();if(!map.navigation)throw new InvalidOperationException("缺少岛屿界面导航。");
            var browse=flow.islandPage.transform.Find("Browse section");var walk=flow.islandPage.transform.Find("Walk In UI");if(!browse||!walk)throw new InvalidOperationException("缺少岛屿浏览或 Walk In 界面。");
            var oldBrowse=browse.Find("Island Map Button");if(oldBrowse)Object.DestroyImmediate(oldBrowse.gameObject);
            var oldWalk=walk.Find("Island Map Button");if(oldWalk)Object.DestroyImmediate(oldWalk.gameObject);
            var browseOpen=Button(browse,"Island Map Button",1500,335,78,75,"地图",18,Card);UnityEventTools.AddPersistentListener(browseOpen.onClick,map.Open);
            var walkOpen=Button(walk,"Island Map Button",0,0,140,56,"地图  [Tab]",18,Card);var wr=(RectTransform)walkOpen.transform;wr.anchorMin=wr.anchorMax=wr.pivot=new Vector2(1,0);wr.anchoredPosition=new Vector2(-100,116);UnityEventTools.AddPersistentListener(walkOpen.onClick,map.Open);
            var oldMini=walk.Find("Swimming Minimap");if(oldMini)Object.DestroyImmediate(oldMini.gameObject);
            var mini=Box("Swimming Minimap",walk,0,0,260,260,Dark,false);mini.anchorMin=mini.anchorMax=mini.pivot=new Vector2(1,1);mini.anchoredPosition=new Vector2(-24,-24);map.miniMap=mini.gameObject;
            var miniTexture=Rect("Map image",mini,8,8,244,244);var miniRaw=miniTexture.gameObject.AddComponent<RawImage>();miniRaw.raycastTarget=false;miniTexture.gameObject.AddComponent<RectMask2D>();map.miniImage=miniRaw;
            var miniLayer=Rect("Markers",miniTexture,0,0,244,244);miniLayer.anchorMin=Vector2.zero;miniLayer.anchorMax=Vector2.one;miniLayer.offsetMin=Vector2.zero;miniLayer.offsetMax=Vector2.zero;map.miniMarkerLayer=miniLayer;
            map.miniSiteMarkers=new Text[32];map.miniSiteRanges=new MapRangeCircle[32];for(int i=0;i<map.miniSiteMarkers.Length;i++){var label=Label(miniLayer,"?",0,0,22,22,17,White);label.name="Site "+(i+1);label.alignment=TextAnchor.MiddleCenter;var r=label.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=Vector2.zero;map.miniSiteRanges[i]=AddRange(label.transform,1.5f);label.gameObject.SetActive(false);map.miniSiteMarkers[i]=label;}
            var miniPlayer=Label(miniLayer,"▲",0,0,24,24,21,new Color(1,.85f,.32f));miniPlayer.alignment=TextAnchor.MiddleCenter;var mpr=miniPlayer.rectTransform;mpr.anchorMin=mpr.anchorMax=mpr.pivot=new Vector2(.5f,.5f);mpr.anchoredPosition=Vector2.zero;map.miniPlayerMarker=mpr;mini.gameObject.SetActive(false);
            var shade=Box("Map panel",root,0,0,1600,900,new Color(.01f,.10f,.13f,.83f),true);map.panel=shade.gameObject;
            var body=Box("Map body",shade,95,45,1410,810,Dark,true);
            Label(body,"岛屿地图",30,14,500,48,28,White);var close=Button(body,"Close",1342,14,42,42,"×",28,Card);UnityEventTools.AddPersistentListener(close.onClick,map.Close);
            var mapRect=Rect("Map",body,25,70,720,720);var raw=mapRect.gameObject.AddComponent<RawImage>();raw.color=Color.white;raw.raycastTarget=true;map.mapImage=raw;mapRect.gameObject.AddComponent<RectMask2D>();mapRect.gameObject.AddComponent<IslandMapInput>().map=map;
            var markerLayer=Rect("Markers",mapRect,0,0,720,720);markerLayer.anchorMin=Vector2.zero;markerLayer.anchorMax=Vector2.one;markerLayer.offsetMin=Vector2.zero;markerLayer.offsetMax=Vector2.zero;map.markerLayer=markerLayer;
            map.siteMarkers=new Button[32];map.siteRanges=new MapRangeCircle[32];for(int i=0;i<map.siteMarkers.Length;i++){var marker=Button(markerLayer,"Site "+(i+1),0,0,38,38,"?",22,Card);var mr=(RectTransform)marker.transform;mr.anchorMin=mr.anchorMax=mr.pivot=new Vector2(.5f,.5f);mr.anchoredPosition=Vector2.zero;map.siteMarkers[i]=marker;map.siteRanges[i]=AddRange(marker.transform,2.5f);marker.gameObject.SetActive(false);}
            for(int i=0;i<map.siteMarkers.Length;i++){var nav=new Navigation{mode=Navigation.Mode.Explicit,selectOnRight=close,selectOnUp=map.siteMarkers[Mathf.Max(0,i-1)],selectOnDown=map.siteMarkers[Mathf.Min(map.siteMarkers.Length-1,i+1)]};map.siteMarkers[i].navigation=nav;}
            close.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=map.siteMarkers[0]};
            var player=Label(markerLayer,"▲",0,0,32,32,26,new Color(1,.85f,.32f));player.alignment=TextAnchor.MiddleCenter;var pr=player.rectTransform;pr.anchorMin=pr.anchorMax=pr.pivot=new Vector2(.5f,.5f);pr.anchoredPosition=Vector2.zero;map.playerMarker=pr;player.gameObject.SetActive(false);
            var info=Box("Island information",body,775,70,605,720,Card,false);
            map.islandName=Label(info,"岛屿",26,20,550,50,27,White);
            map.terrain=Label(info,"地形特色",26,105,550,80,20,White);
            map.known=Label(info,"已知海洋生态",26,210,550,85,20,White);
            map.progress=Label(info,"自然资源发现  0 / 0",26,325,550,42,20,new Color(.65f,.92f,.82f));
            map.selected=Label(info,"点击标记查看信息",26,400,550,90,20,White);
            Label(info,"拖动地图 · 滚轮缩放\n潜入海中并观察鱼群，确认发现点",26,605,550,75,17,new Color(.72f,.89f,.86f));
            var notice=Label(root,"",550,95,500,50,22,White);notice.alignment=TextAnchor.MiddleCenter;map.notification=notice;notice.gameObject.SetActive(false);shade.gameObject.SetActive(false);map.navigation.Register(IslandUINavigation.Section.Map,shade.gameObject);EditorUtility.SetDirty(map.navigation);
            var detail=flow.detailPanel.transform;var oldPreview=detail.Find("Island Preview");if(oldPreview)Object.DestroyImmediate(oldPreview.gameObject);
            var previewRect=Rect("Island Preview",detail,245,154,125,125);var previewImage=previewRect.gameObject.AddComponent<RawImage>();previewImage.raycastTarget=false;
            var preview=GetOrAdd<IslandPreviewPanel>(flow.detailPanel);var previewCamera=GetOrAdd<Camera>(Child(islandManagers.transform,"Island Preview Camera"));previewCamera.enabled=false;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.03f,.32f,.42f);preview.image=previewImage;preview.previewCamera=previewCamera;flow.islandPreview=preview;
            var description=flow.detailDescription.rectTransform;description.sizeDelta=new Vector2(205,description.sizeDelta.y);flow.detailDescription.fontSize=15;
            ConfigureSites(flow.catalog);
            EditorUtility.SetDirty(nature);EditorUtility.SetDirty(flow.islandController.islandScope);EditorUtility.SetDirty(flow);EditorUtility.SetDirty(map);EditorUtility.SetDirty(preview);EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
        }
        static int EnsureFishLayer()
        {
            int existing=LayerMask.NameToLayer("NatureFish");if(existing>=0)return existing;
            var assets=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");var tagManager=new SerializedObject(assets[0]);var layers=tagManager.FindProperty("layers");
            for(int i=8;i<layers.arraySize;i++){var layer=layers.GetArrayElementAtIndex(i);if(!string.IsNullOrEmpty(layer.stringValue))continue;layer.stringValue="NatureFish";tagManager.ApplyModifiedPropertiesWithoutUndo();return i;}
            throw new InvalidOperationException("没有可用的图层来隐藏地图中的鱼模型。");
        }
        static void ConfigureSites(ArrivalIslandCatalog catalog)
        {
            foreach(var island in catalog.islands){if(!island)continue;if(island.terrainFeatures==null||island.terrainFeatures.Length==0)island.terrainFeatures=new[]{"海岛","浅海"};if(island.mapHalfSize<=0)island.mapHalfSize=95;EditorUtility.SetDirty(island);}
        }
        static GameObject Child(Transform parent,string name){var existing=parent.Find(name);if(existing)return existing.gameObject;var go=new GameObject(name);go.transform.SetParent(parent,false);return go;}
        static T GetOrAdd<T>(GameObject go) where T:Component {var component=go.GetComponent<T>();return component?component:go.AddComponent<T>();}
        static RectTransform Rect(string name,Transform parent,float x,float y,float width,float height){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);return rect;}
        static RectTransform Box(string name,Transform parent,float x,float y,float width,float height,Color color,bool raycast){var rect=Rect(name,parent,x,y,width,height);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=raycast;return rect;}
        static Text Label(Transform parent,string value,float x,float y,float width,float height,int size,Color color){var rect=Rect("Text",parent,x,y,width,height);var text=rect.gameObject.AddComponent<Text>();text.font=font;text.text=value;text.fontSize=size;text.color=color;text.alignment=TextAnchor.MiddleLeft;text.raycastTarget=false;return text;}
        static Button Button(Transform parent,string name,float x,float y,float width,float height,string caption,int size,Color color){var rect=Box(name,parent,x,y,width,height,color,true);var button=rect.gameObject.AddComponent<Button>();var label=Label(rect,caption,0,0,width,height,size,White);label.alignment=TextAnchor.MiddleCenter;return button;}
        public static MapRangeCircle AddRange(Transform parent,float thickness){var rect=Rect("Fish school range",parent,0,0,32,32);rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=Vector2.zero;rect.SetAsFirstSibling();rect.gameObject.AddComponent<CanvasRenderer>();var ring=rect.gameObject.AddComponent<MapRangeCircle>();ring.raycastTarget=false;ring.sprite=UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CoralBayNext/Art/UI/Range.png");ring.color=new Color(.35f,1,.76f,.88f);return ring;}
    }
}
