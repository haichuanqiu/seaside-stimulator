using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using PearlTide.Presentation;

namespace PearlTide.Editor
{
    public static partial class PearlAuthoring
    {
        // An editor may still be playing the old scene while the scripts are updated.
        // Migrate only the saved arrival scene, never a live session or a dirty scene.
        [InitializeOnLoadMethod]
        static void WatchForLegacyCatalogue()
        {
            EditorApplication.delayCall+=UpgradeSavedCatalogue;
            UnityEditor.SceneManagement.EditorSceneManager.sceneOpened+=OnCatalogueSceneOpened;
            EditorApplication.playModeStateChanged+=OnCataloguePlayMode;
        }

        static void OnCatalogueSceneOpened(UnityEngine.SceneManagement.Scene scene,
            UnityEditor.SceneManagement.OpenSceneMode mode)
        {
            if(scene.path=="Assets/PearlTide/Scenes/PearlTide_Arrival.unity")
                EditorApplication.delayCall+=UpgradeSavedCatalogue;
        }

        static void OnCataloguePlayMode(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall+=UpgradeSavedCatalogue;
        }

        static void UpgradeSavedCatalogue()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
               UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/PearlTide/Scenes/PearlTide_Arrival.unity")return;
            if(UpgradeGallery() is "present" or "saved")
            {
                UnityEditor.SceneManagement.EditorSceneManager.sceneOpened-=OnCatalogueSceneOpened;
                EditorApplication.playModeStateChanged-=OnCataloguePlayMode;
            }
        }

        public static string UpgradeGallery()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(Application.isPlaying || scene.isDirty || scene.name!="PearlTide_Arrival")return "busy";
            var view=Object.FindFirstObjectByType<PortView>(FindObjectsInactive.Include);
            if(!view || view.gameObject.scene!=scene)return "missing";
            if(view.gallery && view.galleryClose && view.itemScroll && view.toolDock)return "present";
            if(!view.itemScroll)
            {
                if(view.gallery)Object.DestroyImmediate(view.gallery);
                Catalogue(view);
            }
            if(!view.galleryClose)
            {
                if(view.houseStrip)Object.DestroyImmediate(view.houseStrip);
                HouseStrip(view);
            }
            else if(!view.toolDock)ObjectTools(view);
            EditorUtility.SetDirty(view);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            return UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene)?"saved":"failed";
        }

        static void ObjectTools(PortView a)
        {
            var dock=a.toolDock=Cut(a.bench.transform,"Object tools",0,0,410,0,C("F3EBD6"),0,true);
            dock.anchorMin=Vector2.zero;
            dock.anchorMax=dock.pivot=Vector2.up;
            dock.offsetMin=Vector2.zero;
            dock.offsetMax=new Vector2(410,-57.6f);
            a.toolActions=new Button[8];
            for(int i=0;i<a.toolActions.Length;i++)
            {
                var b=a.toolActions[i]=Key(dock,"Operation "+i,"",0,0,180,40,Leaf,Shell,18);
                Pin((RectTransform)b.transform,0,0);
            }
            a.toolPlus=Key(a.houseStrip.transform,"Insert point","+",0,56,72,68,C("FFCE6B"),Lagoon,39);
            Pin((RectTransform)a.toolPlus.transform,.5f,0);
            a.toolPlus.gameObject.SetActive(false);
            dock.gameObject.SetActive(false);
        }

        static void HouseStrip(PortView a)
        {
            var panel=Layer(a.bench.transform,"House navigation");
            a.houseStrip=panel.gameObject;
            var tabs=Cut(panel,"House tabs",0,-36,0,72,C("073A43F5"),0,true);
            tabs.anchorMin=new Vector2(0,1);tabs.anchorMax=Vector2.one;
            Button Tab(string label,float x,float width)
            {
                var button=Key(tabs,label,label,x,0,width,46,Leaf,Shell,22);
                Pin((RectTransform)button.transform,0,.5f);
                return button;
            }
            a.homeTab=Tab("房名",112,178);
            var name=a.homeTab.GetComponentInChildren<Text>(true);
            name.resizeTextForBestFit=true;name.resizeTextMinSize=14;name.resizeTextMaxSize=22;
            a.remodelTab=Tab("修房",262,108);
            a.enterTab=Tab("进入",384,122);
            a.wallsTab=Tab("切换墙面",407,132);
            Pin((RectTransform)a.wallsTab.transform,1,.5f);
            ((RectTransform)a.wallsTab.transform).anchoredPosition=new Vector2(-162,0);
            Button Icon(Transform parent,HouseCommandIcon.Shape shape,float y)
            {
                bool back=shape==HouseCommandIcon.Shape.Back;
                var button=Key(parent,shape.ToString(),null,-51,y,52,52,back?Leaf:Shell,Lagoon);
                Pin((RectTransform)button.transform,1,back?.5f:0);
                var icon=Box(button.transform,"Symbol",0,1,30,30).gameObject.AddComponent<HouseCommandIcon>();
                icon.shape=shape;
                icon.color=back?Shell:shape==HouseCommandIcon.Shape.Remove?C("AB492F"):Lagoon;
                icon.raycastTarget=false;
                return button;
            }
            a.houseBack=Icon(tabs,HouseCommandIcon.Shape.Back,0);
            a.galleryClose=Icon(panel,HouseCommandIcon.Shape.Close,-44);
            Pin((RectTransform)a.galleryClose.transform,1,1);
            a.houseTurn=Icon(panel,HouseCommandIcon.Shape.Turn,0);
            a.houseRemove=Icon(panel,HouseCommandIcon.Shape.Remove,0);
            a.houseUndo=Icon(panel,HouseCommandIcon.Shape.Undo,0);
            a.houseRedo=Icon(panel,HouseCommandIcon.Shape.Redo,0);
            a.PositionHouseCommands();
            ObjectTools(a);
            a.houseStrip.SetActive(false);
        }

        static void ApplyWorkshopLayout(PortView a)
        {
            void Set(Component c,float x,float y,float w,float h,float scale=1f)
            {
                var r=(RectTransform)c.transform;
                r.sizeDelta=new Vector2(w,h);
                r.anchoredPosition=new Vector2(x,y);
                r.localScale=Vector3.one*scale;
            }
            Set(a.undo.transform.parent,-260,-42,580,66,.84f);
            Set(a.cost.transform.parent,143,-42,280,64,.86f);
            Set(a.detail.transform,282,-61,616,102,.86f);
            Set(a.subject,-260,0,64,64);
            Set(a.focus,-27,20,376,38);
            Set(a.summary,39,-20,508,36);
            Set(a.quitTask,241,19,101,43);
            Set(a.shelf.transform,-94,-66,164,640,.91f);
            var bar=(RectTransform)a.full.transform;
            Pin(bar,0,1);
            Set(bar,422,-42,920,60,.87f);
            Set(bar.Find("Band"),0,0,920,60);
            Set(a.fullTip,-78,0,722,54);
            a.fullTip.resizeTextForBestFit=true;
            a.fullTip.resizeTextMinSize=15;
            a.fullTip.resizeTextMaxSize=20;
            Set(a.advancedBack,373,0,144,46);
            a.advancedBack.GetComponentInChildren<Text>(true).text="返回";
        }

        static void Gallery(PortView a)
        {
            void Rect(Component c,float x,float y,float w,float h,float ax=.5f,float ay=.5f)
            {
                var r=(RectTransform)c.transform;
                Pin(r,ax,ay);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
            }
            var bench=a.bench.transform;
            Rect(a.detail.transform,332,-74,616,106,0,1);
            a.detail.GetComponent<Image>().color=C("073A43DF");
            Rect(a.subject,-256,0,72,72);
            Rect(a.focus,-49,20,392,40);
            Rect(a.summary,39,-20,510,38);
            Rect(a.quitTask,241,20,101,43);
            a.summary.resizeTextForBestFit=true;a.summary.resizeTextMinSize=15;a.summary.resizeTextMaxSize=19;
            a.focus.resizeTextForBestFit=true;a.focus.resizeTextMinSize=16;a.focus.resizeTextMaxSize=25;
            Rect(a.shelf.transform,-111,-20,164,640,1,.5f);
            a.shelf.GetComponent<Image>().enabled=false;
            for(int i=0;i<a.actions.Length;i++)
            {
                Rect(a.actions[i],0,-80*i,154,62);
                Rect(a.drawings[i],-50,0,39,39);
                Rect(a.verbs[i],20,0,108,44);
                a.verbs[i].fontSize=19;
                a.verbs[i].resizeTextForBestFit=true;a.verbs[i].resizeTextMinSize=14;a.verbs[i].resizeTextMaxSize=19;
            }
            Catalogue(a);
        }

        static void Catalogue(PortView a)
        {
            var tray=Cut(a.bench.transform,"Catalogue",0,82,1480,194,C("073A43E6"),34,true);
            Pin(tray,.5f,0);
            tray.localScale=Vector3.one*.75f;
            a.gallery=tray.gameObject;
            string[] labels={"开业设施","房屋","道路","家具","户外","水景","绿植"};
            a.categories=new Button[labels.Length];
            for(int i=0;i<labels.Length;i++)
                a.categories[i]=Key(tray,"Category "+i,labels[i],-534+178*i,62,164,42,Leaf,Shell,21);
            a.slideLeft=Key(tray,"Left","‹",-685,62,66,44,Leaf,Shell,32);
            a.slideRight=Key(tray,"Right","›",685,62,66,44,Leaf,Shell,32);
            var viewport=Box(tray,"Items",0,-27,1440,124);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            var content=Box(viewport,"Strip",0,0,1440,124);
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(0,.5f);
            content.anchoredPosition=Vector2.zero;
            var scroll=a.itemScroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content=content;
            scroll.viewport=viewport;
            scroll.horizontal=true;
            scroll.vertical=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=108;
            scroll.decelerationRate=.045f;
            const int pool=11;
            a.goods=new Button[pool];a.thumbnails=new Image[pool];a.captions=new Text[pool];a.itemKeys=new Text[pool];
            for(int i=0;i<pool;i++)
            {
                var tile=a.goods[i]=Key(content,"Item "+i,null,72+i*144,0,132,116,C("FFF5D9"),Lagoon);
                Pin((RectTransform)tile.transform,0,.5f);
                var icon=Box(tile.transform,"Thumbnail",0,12,94,78).gameObject.AddComponent<Image>();
                icon.raycastTarget=false;icon.preserveAspect=true;a.thumbnails[i]=icon;
                var caption=a.captions[i]=Inky(tile.transform,"",0,-39,126,32,18,Lagoon,true);
                caption.resizeTextForBestFit=true;caption.resizeTextMinSize=13;caption.resizeTextMaxSize=20;
                var badge=Cut(tile.transform,"Key",-50,42,26,26,Lagoon,12,true);
                a.itemKeys[i]=Inky(badge,"",0,0,26,26,17,Shell,true);
            }
            foreach(var button in tray.GetComponentsInChildren<Button>(true))
                button.navigation=new Navigation{mode=Navigation.Mode.None};
        }
    }
}
