using System.Collections.Generic;
using System.IO;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CoralBayNext.Editor
{
    public static class ArrivalFlowSetup
    {
        public const string ScenePath="Assets/CoralBayNext/Scenes/CoralBayNext_Arrival.unity";
        static readonly Color Sea=new Color(.04f,.53f,.64f),Deep=new Color(.025f,.30f,.38f),Glass=new Color(.035f,.29f,.34f,.95f),Sand=new Color(.91f,.83f,.61f),Green=new Color(.24f,.55f,.37f),White=new Color(.91f,.97f,.94f),Gold=new Color(1,.86f,.61f);
        static Font font;
        static List<Text> wallets;
        [MenuItem("Tools/Coral Bay Next/Open Arrival Flow")]
        public static void Open()
        {
            if(EditorApplication.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(ScenePath))EditorSceneManager.OpenScene(ScenePath);else Create();
        }
        public static void Create()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");wallets=new List<Text>();
            var camera=new GameObject("Background Camera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Sea;camera.orthographic=true;camera.tag="MainCamera";
            var events=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var canvas=new GameObject("Arrival Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.5f;
            var frame=Box("Layout 1600x900",canvas.transform,0,0,1600,900,Sea);frame.anchorMin=frame.anchorMax=frame.pivot=new Vector2(.5f,.5f);frame.anchoredPosition=Vector2.zero;
            var flow=canvas.AddComponent<ArrivalFlow>();
            var home=Box("01 Home",frame,0,0,1600,900,Sea);flow.homePage=home.gameObject;
            Resort(home,false);Label(home,"珊瑚湾",104,92,400,85,54);Label(home,"C O R A L   B A Y",110,180,370,35,18);
            Wallet(home,1280,28);
            var resume=Button(home,"Continue editing",104,330,440,112,"继续编辑                      ›",27);UnityEventTools.AddPersistentListener(resume.onClick,flow.ContinueEditing);
            flow.homeSubtitle=Label(resume.transform,"蓝湾岛 · 方案 A",20,68,380,32,17);
            var choose=Button(home,"Choose island",104,468,440,78,"选择岛屿                      ›",25);UnityEventTools.AddPersistentListener(choose.onClick,flow.ShowMap);
            var settings=Button(home,"Settings",84,820,125,42,"设置",17);var quit=Button(home,"Quit",230,820,145,42,"退出游戏",17);UnityEventTools.AddPersistentListener(quit.onClick,flow.Quit);
            var homeCollect=Box("Home income",home,1120,776,432,92,Glass);Label(homeCollect,"离线收入\n待收取",18,15,110,60,17);flow.homeIncome=Label(homeCollect,"2,180",142,15,142,60,32);
            var hc=Button(homeCollect,"Collect",310,26,100,40,"收取",18);UnityEventTools.AddPersistentListener(hc.onClick,flow.CollectHome);

            var map=Box("02 Island selection",frame,0,0,1600,900,Sea);flow.mapPage=map.gameObject;
            Label(map,"珊瑚湾 / CORAL BAY",44,24,460,40,21);var back=Button(map,"Back home",36,76,210,46,"‹   选择岛屿",23);UnityEventTools.AddPersistentListener(back.onClick,flow.ShowHome);Wallet(map,1280,24);
            // Simple colored Image rectangles stand in for island art, reefs and vegetation.
            for(int i=0;i<8;i++)IslandArt(map,"Small reef "+i,105+i*180,160+(i%3)*220,75,36);
            flow.islands=new ArrivalFlow.Island[6];
            string[] names={"棕榈岛","蓝湾岛","落日岛","海风岛","月牙岛","礁石岛"};
            int[] xs={190,600,970,620,330,1010},ys={330,190,345,500,680,630},cost={0,0,0,25000,40000,60000},rates={96,164,60,0,0,0},pending={640,2180,0,0,0,0};
            for(int i=0;i<6;i++)
            {
                var root=Box(names[i],map,xs[i],ys[i],220,145,Color.clear);var highlight=Box("Selection highlight",root,-10,-10,240,165,Gold);highlight.gameObject.SetActive(false);
                IslandArt(root,"Island placeholder",0,0,220,100);
                var button=Button(root,"Select "+names[i],12,62,196,75,names[i],22);var label=button.GetComponentInChildren<Text>();label.alignment=TextAnchor.UpperCenter;
                var badge=Label(button.transform,i<3?(pending[i]>0?"待收取  "+pending[i].ToString("N0"):"经营中"):"未解锁 · "+cost[i].ToString("N0"),4,40,188,27,15);badge.alignment=TextAnchor.MiddleCenter;
                flow.islands[i]=new ArrivalFlow.Island{name=names[i],owned=i<3,price=cost[i],income=rates[i],uncollected=pending[i],selection=highlight.gameObject,badge=badge};
                UnityEventTools.AddIntPersistentListener(button.onClick,flow.SelectIsland,i);
            }
            var totals=Box("Group income",map,880,818,680,58,Glass);Label(totals,"集团收益   +320 / 分钟",18,6,300,44,19);flow.mapIncome=Label(totals,"2,820",405,6,125,44,23);var all=Button(totals,"Collect all",540,8,120,42,"收取",18);UnityEventTools.AddPersistentListener(all.onClick,flow.CollectAll);
            var detail=Box("03 Selected island detail",map,1160,122,400,640,Glass);detail.GetComponent<Image>().raycastTarget=true;flow.detailPanel=detail.gameObject;
            flow.detailTitle=Label(detail,"蓝湾岛",26,20,300,45,30);var dc=Button(detail,"Close detail",345,16,40,40,"×",24);UnityEventTools.AddPersistentListener(dc.onClick,flow.CloseDetail);
            flow.detailStatus=Label(detail,"方案 A · 经营中",26,70,350,35,16);Box("Divider",detail,26,122,348,2,new Color(.3f,.6f,.61f));
            flow.detailDescription=Label(detail,"经营定位     高端 · 私密度假\n\n特色灵感     6 / 10 已完成\n\n自然特色     宁静海湾 · 椰树 · 日落海景",26,148,350,210,18);flow.detailRate=Label(detail,"净收益                    +164 / 分钟",26,374,350,40,18);
            Label(detail,"待收取",26,428,90,36,18);flow.detailIncome=Label(detail,"2,180",120,423,150,45,30);flow.detailCollect=Button(detail,"Collect island",286,426,88,40,"收取",17);UnityEventTools.AddPersistentListener(flow.detailCollect.onClick,flow.CollectSelected);
            flow.enterButton=Button(detail,"Enter island",26,504,348,58,"进入岛屿   ›",24,true);UnityEventTools.AddPersistentListener(flow.enterButton.onClick,flow.EnterIsland);
            flow.managePlans=Button(detail,"Manage plans",26,580,348,40,"管理方案  ›",17);

            var island=Box("04 Inside island",frame,0,0,1600,900,Sea);flow.islandPage=island.gameObject;Resort(island,true);
            var exitIsland=Button(island,"Back to map",24,22,48,48,"‹",32);UnityEventTools.AddPersistentListener(exitIsland.onClick,flow.ShowMap);
            flow.islandTitle=Label(island,"蓝湾岛 | 方案 A · 度假",92,25,610,45,22);Wallet(island,1015,24);flow.islandRate=Label(island,"净收益 +164 / 分钟",1270,30,240,36,17);
            var islandSettings=Button(island,"Settings",1520,24,52,44,"设置",15);
            var tools=Box("Bottom tools - intentionally unbound",island,500,800,560,68,Glass);
            string[] toolNames={"建造","Walk In","灵感","方案"};
            for(int i=0;i<toolNames.Length;i++)Button(tools,"Tool "+toolNames[i],i*140+5,6,130,56,toolNames[i],22);
            Button(island,"Camera placeholder",1162,812,58,52,"相机",16);
            var islandCollect=Box("Island income",island,1240,800,326,68,Glass);flow.islandIncome=Label(islandCollect,"待收取 2,180",15,12,185,44,18);var ic=Button(islandCollect,"Collect",218,12,92,44,"收取",18,true);UnityEventTools.AddPersistentListener(ic.onClick,flow.CollectSelected);

            var settingsPage=Dialog(frame,"Settings dialog","设置",out var settingsBody);flow.settingsPanel=settingsPage.gameObject;Label(settingsBody,"珊瑚湾",32,80,480,45,26);Label(settingsBody,"设置功能将在后续接入。",32,140,480,65,19);
            UnityEventTools.AddBoolPersistentListener(settings.onClick,settingsPage.gameObject.SetActive,true);UnityEventTools.AddBoolPersistentListener(islandSettings.onClick,settingsPage.gameObject.SetActive,true);
            var plansPage=Dialog(frame,"Plans dialog","管理方案",out var plansBody);flow.plansPanel=plansPage.gameObject;Label(plansBody,"方案 A                         当前方案",32,92,490,48,22);Label(plansBody,"方案管理功能将在后续接入。",32,166,490,55,18);UnityEventTools.AddBoolPersistentListener(flow.managePlans.onClick,plansPage.gameObject.SetActive,true);
            flow.walletLabels=wallets.ToArray();map.gameObject.SetActive(false);island.gameObject.SetActive(false);detail.gameObject.SetActive(false);
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
            ArrivalIslandSetup.Install();
            // This is an independent scene. Never override Play startup or project build scenes.
        }
        static void Wallet(Transform parent,float x,float y){var bar=Box("Wallet",parent,x,y,280,44,Glass);wallets.Add(Label(bar,"集团资金   8,450",12,0,256,44,18));}
        static RectTransform Dialog(Transform parent,string name,string title,out RectTransform body)
        {
            var shade=Box(name,parent,0,0,1600,900,new Color(0,.1f,.13f,.7f));shade.GetComponent<Image>().raycastTarget=true;
            body=Box("Dialog body",shade,510,275,580,340,Glass);Label(body,title,30,20,440,40,28);var close=Button(body,"Close",512,16,46,46,"×",25);UnityEventTools.AddBoolPersistentListener(close.onClick,shade.gameObject.SetActive,false);shade.gameObject.SetActive(false);return shade;
        }
        static void IslandArt(Transform parent,string name,float x,float y,float w,float h)
        {
            var reef=Box(name,parent,x,y,w,h,new Color(.18f,.73f,.72f));Box("Sand",reef,w*.08f,h*.15f,w*.84f,h*.75f,Sand);Box("Vegetation",reef,w*.22f,h*.2f,w*.48f,h*.36f,Green);
        }
        static void Resort(Transform parent,bool wide)
        {
            Box("Sky placeholder",parent,0,0,1600,250,new Color(.28f,.72f,.86f));Box("Horizon",parent,0,250,1600,110,new Color(.12f,.62f,.71f));
            Box("Shallow water",parent,600,370,1000,410,new Color(.12f,.67f,.69f));Box("Sand bank",parent,710,320,570,210,Sand);
            Box("Boardwalk main",parent,650,560,850,48,new Color(.57f,.42f,.26f));Box("Boardwalk branch",parent,1030,425,45,355,new Color(.57f,.42f,.26f));
            for(int i=0;i<5;i++){float x=730+i*95;Box("Palm trunk "+i,parent,x,265,14,130,new Color(.42f,.34f,.22f));Box("Palm canopy "+i,parent,x-30,250,76,35,Green);}
            int count=wide?6:4;for(int i=0;i<count;i++){float x=(wide?440:790)+(i%3)*340,y=410+(i/3)*210;var deck=Box("Villa "+(i+1),parent,x,y,260,160,new Color(.72f,.56f,.36f));Box("Walls",deck,35,24,190,100,new Color(.94f,.91f,.8f));Box("Door",deck,108,72,42,58,Deep);Box("Roof placeholder",deck,12,0,236,55,new Color(.94f,.67f,.29f));}
        }
        static RectTransform Box(string name,Transform parent,float x,float y,float w,float h,Color color)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var r=go.GetComponent<RectTransform>();Position(r,x,y,w,h);go.GetComponent<Image>().color=color;go.GetComponent<Image>().raycastTarget=false;return r;
        }
        static Text Label(Transform parent,string value,float x,float y,float w,float h,int size)
        {
            var go=new GameObject("Text "+value,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);Position(go.GetComponent<RectTransform>(),x,y,w,h);var t=go.GetComponent<Text>();t.font=font;t.text=value;t.fontSize=size;t.color=White;t.raycastTarget=false;t.alignment=TextAnchor.MiddleLeft;t.horizontalOverflow=HorizontalWrapMode.Wrap;return t;
        }
        static Button Button(Transform parent,string name,float x,float y,float w,float h,string caption,int size,bool primary=false)
        {
            var rect=Box(name,parent,x,y,w,h,primary?Gold:Glass);var image=rect.GetComponent<Image>();image.raycastTarget=true;var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            var colors=button.colors;colors.highlightedColor=new Color(.8f,1,1);colors.pressedColor=new Color(.6f,.8f,.8f);colors.disabledColor=new Color(.5f,.5f,.5f,.65f);button.colors=colors;
            var text=Label(rect,caption,8,0,w-16,h,size);text.alignment=TextAnchor.MiddleCenter;if(primary)text.color=Deep;return button;
        }
        static void Position(RectTransform rect,float x,float y,float w,float h){rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);}
    }
}
