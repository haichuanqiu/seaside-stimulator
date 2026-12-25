using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Linq;
using PearlTide.Presentation;
using static PearlTide.Presentation.IslandPaper;

namespace PearlTide.Editor
{
    // Design-time only. The player loads an authored UI hierarchy and five prefab definitions.
    public static partial class PearlAuthoring
    {
        const string Root="Assets/PearlTide/";
        const string Art=Root+"Art/Nursery/";
        static readonly string[] Shapes={"Thicket","Diadem","Terraces","Scroll","Forest","Rosette","Maze","Antler","Cascade","Bloom"};
        static readonly string[] Dyes={"Pink","Teal","Yellow","Purple","Teal","Pink","Teal","Yellow","Purple","Pink"};
        static Sprite Icon(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Root+"Art/UI/"+name+".png");
        static Sprite Coral(int i)
        {
            string path=Art+"Fragment"+new[]{0,1,2,3,4,5,2,1,0,3}[i]+"-"+Dyes[i]+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.textureType!=TextureImporterType.Sprite||importer.spriteImportMode!=SpriteImportMode.Single)
            {
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Single;
                importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        static Color C(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
            return r;
        }
        static void Pin(RectTransform r,float x,float y) {r.anchorMin=r.anchorMax=new Vector2(x,y);}
        static Image ImageOf(Transform p,string name,float x,float y,float w,float h,Color c,Sprite sprite=null)
        {
            var image=Box(p,name,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite=sprite;image.color=c;image.raycastTarget=false;image.preserveAspect=sprite;
            return image;
        }
        static Text Label(Transform p,string text,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var t=Box(p,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            t.alignment=align;t.text=text;t.color=color;t.fontSize=size;t.raycastTarget=false;
            t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.supportRichText=false;
            return t;
        }
        static Button Btn(Transform p,string name,string copy,float x,float y,float w,float h,int size,Color bg,Color ink)
        {
            var img=ImageOf(p,name,x,y,w,h,bg);
            img.raycastTarget=true;
            img.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            img.type=Image.Type.Sliced;
            var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=b.colors;colors.highlightedColor=C("FFE1AE");colors.pressedColor=C("E1B575");b.colors=colors;
            if(copy!=null)Label(img.transform,copy,0,0,w-6,h,size,ink,TextAnchor.MiddleCenter);
            return b;
        }
        static GameObject Reef(int i)
        {
            string id="tide-"+i;
            var cat=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset");
            var baseItem=cat.FindDefinition("reef-rock-06") as BuildingItemDefinition;
            var def=cat.FindDefinition(id) as BuildingItemDefinition;
            if(def)return def.prefab;
            if(!baseItem)throw new InvalidOperationException("Missing rock");
            var m=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"Resort/Reef/Resources/PearlResort/"+Shapes[i]+".asset");
            if(!m)throw new InvalidOperationException("缺少珊瑚网格 "+Shapes[i]);
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color=C(new[]{"F37961","2CC9B3","F8B44F","B688F5","65DED1","FE879E","53E5DF","FBC64F","9E89F1","FF889D"}[i]);
            mat.SetFloat("_Smoothness",.2f);mat.SetFloat("_Cull",0);
            mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",mat.color*.13f);
            AssetDatabase.CreateAsset(mat,Art+id+".mat");
            var root=new GameObject(id);
            var visual=new GameObject("Reef",typeof(MeshFilter),typeof(MeshRenderer));
            visual.transform.SetParent(root.transform,false);
            visual.GetComponent<MeshFilter>().sharedMesh=m;
            visual.GetComponent<MeshRenderer>().sharedMaterial=mat;
            var size=m.bounds.size;
            float scale=1.65f/Mathf.Max(.05f,size.x,size.z,size.y);
            visual.transform.localScale=Vector3.one*scale;
            visual.transform.localPosition=new Vector3(0,-m.bounds.min.y*scale,0);
            var hit=root.AddComponent<BoxCollider>();
            hit.size=size*scale;hit.center=m.bounds.center*scale+visual.transform.localPosition;
            def=UnityEngine.Object.Instantiate(baseItem);
            def.id=id;def.displayNameKey="item."+id;def.constructionPrice=0;def.icon=Coral(i);
            def.prefab=PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/"+id+".prefab");
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.CreateAsset(def,Root+"Data/"+id+".asset");
            cat.items.Add(def);EditorUtility.SetDirty(cat);
            return def.prefab;
        }
        static ParticleSystem Glow(Transform parent)
        {
            var go=new GameObject("Plankton wake");go.transform.SetParent(parent,false);
            var ps=go.AddComponent<ParticleSystem>();ps.Stop();
            var main=ps.main;main.startLifetime=1.65f;main.startSize=new ParticleSystem.MinMaxCurve(.025f,.085f);
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.startColor=C("36FAFF");
            main.playOnAwake=false;main.startSpeed=.06f;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.32f;
            var emission=ps.emission;emission.rateOverTime=42f;
            var fade=ps.sizeOverLifetime;fade.enabled=true;
            fade.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            string path=Art+"Wake.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));mat.SetColor("_BaseColor",Color.cyan*3);AssetDatabase.CreateAsset(mat,path);}
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
            return ps;
        }
        static void AuthorPause()
        {
            var walk=UnityEngine.Object.FindFirstObjectByType<IslandWalkMode>(FindObjectsInactive.Include);
            var so=new SerializedObject(walk);
            var parent=walk.pausePanel.transform;
            // This hierarchy is owned by the scene. Do not instantiate pause menus on start.
            foreach(string n in new[]{"Perspective","Settings","Display settings"})
                if(parent.Find(n)) UnityEngine.Object.DestroyImmediate(parent.Find(n).gameObject);
            var mount=(RectTransform)parent.Find("Pause stationery");
            mount.sizeDelta=new Vector2(346,294);
            void Fit(Button button,float y)
            {
                var rect=(RectTransform)button.transform;
                rect.anchoredPosition=new Vector2(0,y);
                rect.sizeDelta=new Vector2(298,52);
                var t=button.GetComponentInChildren<Text>(true);
                var r=t.rectTransform;
                r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
                r.offsetMin=r.offsetMax=Vector2.zero;
                t.alignment=TextAnchor.MiddleCenter;t.fontSize=23;
            }
            Fit(walk.resume,93);
            Fit(walk.exit,-93);
            var cam=Btn(parent,"Perspective","视角",0,31,298,52,22,Row,Ink);
            var settings=Btn(parent,"Settings","画质设置",0,-31,298,52,22,Row,Ink);
            var panel=ImageOf(parent,"Display settings",0,0,590,282,Paper);
            panel.raycastTarget=true;
            var root=panel.transform;
            Label(root,"画面质量",0,87,400,50,26,Ink,TextAnchor.MiddleCenter);
            var tiers=so.FindProperty("qualityButtons");
            tiers.arraySize=4;
            string[] names={"低","中","高","极高"};
            for(int i=0;i<4;i++)
                tiers.GetArrayElementAtIndex(i).objectReferenceValue=Btn(root,"Level "+i,names[i],(i-1.5f)*130,5,114,56,22,Row,Ink);
            so.FindProperty("qualityBack").objectReferenceValue=Btn(root,"Back","返回",0,-85,186,52,22,Teal,Paper);
            so.FindProperty("perspectiveButton").objectReferenceValue=cam;
            so.FindProperty("settingsButton").objectReferenceValue=settings;
            so.FindProperty("qualityPanel").objectReferenceValue=panel.gameObject;
            panel.gameObject.SetActive(false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static string Install()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!=Root+"Scenes/PearlTide_Arrival.unity")throw new InvalidOperationException("Wrong scene");
            AuthorPause();
            var session=UnityEngine.Object.FindFirstObjectByType<IslandGameSession>(FindObjectsInactive.Include);
            var so=new SerializedObject(session);
            var field=so.FindProperty("holiday");
            if(field.objectReferenceValue is HolidayView previous)UnityEngine.Object.DestroyImmediate(previous.gameObject);
            var go=new GameObject("Pearl Tide • Travel Desk",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(HolidayView));
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=720;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var v=go.GetComponent<HolidayView>();
            v.reefs=Enumerable.Range(0,10).Select(Reef).ToArray();
            v.glitter=Glow(go.transform);
            v.tide=AssetDatabase.LoadAssetAtPath<Material>(Root+"Scenery/ReefIsles/FireflyCove/Luminous tide.mat");
            v.strand=AssetDatabase.LoadAssetAtPath<Material>(Root+"Scenery/ReefIsles/FireflyCove/Luminous strand.mat");
            if(!v.strand||!v.tide)throw new InvalidOperationException("Missing shore overlay");
            v.illustrations=new[]{Icon("ItemThumbnails/blue-swim-ring"),Icon("ItemThumbnails/bed-blue"),Icon("Camera"),Icon("ItemThumbnails/water-slide"),Icon("ItemThumbnails/sea-house"),
                Coral(0),Coral(1),Coral(2),Coral(3),Icon("ChartIsland")};
            if(v.illustrations.Any(i=>!i))throw new InvalidOperationException("Missing art "+string.Join(",",v.illustrations.Select(i=>i?i.name:"?")));
            var muted=C("566B61");
            var root=go.transform;
            v.grid=Btn(root,"Snap","网格   0.5 m   ›",126,-164,200,46,19,Teal,Paper);
            Pin((RectTransform)v.grid.transform,0,1);
            v.gridText=v.grid.GetComponentInChildren<Text>();
            v.badge=Btn(root,"Guest prompt",null,162,124,280,78,20,Ink,Paper);Pin((RectTransform)v.badge.transform,0,0);
            var badge=v.badge.transform;
            ImageOf(badge,"Shell mail",-101,0,56,56,Color.white,Icon("Letter"));
            v.hint=Label(badge,"",32,15,192,34,22,Paper);
            v.caption=Label(badge,"",32,-15,192,28,16,Gold);
            var notice=ImageOf(root,"Island mail",0,-74,532,100,C("143F40F2"));
            Pin(notice.rectTransform,.5f,1);
            v.notice=notice.gameObject;
            ImageOf(notice.transform,"Stamp",-222,0,53,53,Gold,Icon("Letter"));
            v.noticeTitle=Label(notice.transform,"",32,19,422,34,22,Gold);
            v.noticeBody=Label(notice.transform,"",32,-16,425,38,20,Paper);
            v.noticeBody.resizeTextForBestFit=true;v.noticeBody.resizeTextMinSize=15;v.noticeBody.resizeTextMaxSize=20;
            v.notice.SetActive(false);
            var fog=ImageOf(root,"Reading",0,0,0,0,C("06272990"));fog.raycastTarget=true;
            fog.rectTransform.anchorMin=Vector2.zero;fog.rectTransform.anchorMax=Vector2.one;
            v.book=fog.gameObject;
            var page=Box(fog.transform,"Postcard",0,5,952,550);
            ImageOf(page,"Shadow",6,-9,952,550,C("122D2D7A"));
            ImageOf(page,"Paper",0,0,952,550,Paper);
            ImageOf(page,"Binding",-309,0,334,550,C("DDE3CD"));
            ImageOf(page,"Spine",-142,0,2,550,C("C8C2A8"));
            ImageOf(page,"Header ink",-309,238,334,74,Teal);
            v.byline=Label(page,"",-309,239,330,48,22,Paper,TextAnchor.MiddleCenter);
            v.wallet=Label(page,"",-304,-216,224,42,24,Ink,TextAnchor.MiddleCenter);
            ImageOf(page,"Currency",-420,-216,36,36,C("A46D29"),Icon("Coin"));
            ImageOf(page,"Photo mount",-309,11,278,297,C("FFFAE9")).rectTransform.localEulerAngles=new Vector3(0,0,-4);
            v.art=ImageOf(page,"Souvenir",-309,30,210,195,Color.white,Icon("Cottage"));
            v.artworkTitle=Label(page,"",-309,-93,284,44,21,Teal,TextAnchor.MiddleCenter);
            ImageOf(page,"Tape",-306,161,112,30,C("EFC47FCE")).rectTransform.localEulerAngles=new Vector3(0,0,-9);
            v.close=Btn(page,"Close","×",435,236,48,44,30,Row,Ink);
            v.tabs=new Button[4];
            for(int i=0;i<4;i++)
                v.tabs[i]=Btn(page,"Tab "+i,new[]{"指南","心愿","育苗","航线"}[i],-43+i*124,211,110,46,21,Row,Ink);
            ImageOf(page,"Rule",165,168,532,2,C("D7CDB4"));
            v.headline=Label(page,"",165,112,534,56,32,Ink);
            v.headline.fontStyle=FontStyle.Bold;
            v.body=Label(page,"",165,-14,534,193,22,Ink,TextAnchor.UpperLeft);v.body.lineSpacing=1.15f;
            v.foot=Label(page,"",165,-134,540,46,18,muted);
            v.primary=Btn(page,"Accept","",309,-209,238,60,23,Teal,Paper);
            v.extra=Btn(page,"Alternate","",37,-209,238,60,22,Gold,Ink);
            v.action=v.primary.GetComponentInChildren<Text>();
            v.other=v.extra.GetComponentInChildren<Text>();
            v.book.SetActive(false);v.grid.gameObject.SetActive(false);v.badge.gameObject.SetActive(false);
            AuthorPort(v);
            field.objectReferenceValue=v;so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Root+"Data/BuildingItemCatalog.asset"));
            return "Travel desk and reefs ready";
        }
    }
}
