using Object=UnityEngine.Object;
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
    public static class PearlAuthoring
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
            t.font=IslandUIFont.Display;t.supportRichText=false;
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
        // Construction uses the same baked site identifiers and growth channels as the nursery.
        static void ApplyColony(Material mat,int i)
        {
            mat.shader=Shader.Find("PearlResort/LivingReef");
            mat.DisableKeyword("_EMISSION");
            mat.SetFloat("_Kind",10+(i==6?2:i==2?1:i));
            mat.SetFloat("_Pigments",3);
            var baseTint=C(new[]{"FF4756","09CDC2","FF9028","9854ED","27B7ED","FF4688","0CD4AF","F6892A","7746DB","FA4A97"}[i]);
            var accent=C(new[]{"FF9E26","57FFCE","FF5253","FC59AB","44FAD1","FF8847","56FFE6","FFBE30","E364ED","FF675A"}[i]);
            mat.SetColor("_Pigment",baseTint);
            mat.SetVector("_Colony0",baseTint.linear);
            mat.SetVector("_Colony1",Color.Lerp(baseTint.linear,accent.linear,.64f));
            mat.SetVector("_Colony2",Color.Lerp(baseTint.linear,new Color(.16f,.045f,.15f),.34f));
            if(i==6)
                foreach(var key in AssetDatabase.FindAssets("t:Material",new[]{Root+"Resort"}))
                {
                    var src=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(key));
                    if(src&&src.shader==mat.shader&&src.GetTexture("_Maze")){mat.SetTexture("_Maze",src.GetTexture("_Maze"));break;}
                }
            EditorUtility.SetDirty(mat);
        }

        public static void RefreshColonies()
        {
            for(int i=0;i<Shapes.Length;i++)ApplyColony(AssetDatabase.LoadAssetAtPath<Material>(Art+"tide-"+i+".mat"),i);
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
            var mat=new Material(Shader.Find("PearlResort/LivingReef"));
            ApplyColony(mat,i);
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
        static void NurseryTray(PortView a,Transform parent)
        {
            var t=Cut(parent,"Propagation tray",0,0,1100,674,Shell,42,true);
            a.tray=t.gameObject;
            var shore=Cut(t,"Water",-337,0,427,674,C("BDE4DC"),42);
            Sketch(shore,2,0,114,292);
            Sketch(shore,10,-142,-5,96);
            Inky(shore,"珊瑚育种架",0,268,347,55,34,Lagoon,true);
            a.recipe=Inky(shore,"",-2,-93,390,62,26,Lagoon,true);
            a.instructions=Inky(shore,"",-2,-171,376,95,20,Lagoon);
            a.useCoral=Key(shore,"Decorate","去布置",0,-262,245,62,Leaf,Shell,23,1);
            a.backToBook=Key(t,"Back to field guide","回图鉴",444,277,145,55,Lagoon,Shell);
            var center=Box(t,"Tray",186,-4,608,610);
            Inky(center,"挑选两株亲本",0,277,554,46,25,Lagoon,true,TextAnchor.MiddleLeft);
            string[] names={"绯枝","碧冠","金阶","夜卷"};
            a.parents=new Button[4];
            for(int i=0;i<4;i++)
            {
                var b=a.parents[i]=Key(center,"Mother "+i,null,(i-1.5f)*145,187,130,108,C("F7E1B4"),Lagoon);
                ImageOf(b.transform,"Mother",0,12,76,76,Color.white,Coral(i));
                Inky(b.transform,names[i],0,-35,100,34,19,Lagoon,true);
            }
            Inky(center,"选空格育苗，点成熟的珊瑚收取",0,95,550,37,21,Lagoon,true,TextAnchor.MiddleLeft);
            a.plugs=new Button[8];a.cells=new Text[8];a.strains=new Image[8];
            for(int i=0;i<8;i++)
            {
                var b=a.plugs[i]=Key(center,"Nursery slot "+i,null,(i%4-1.5f)*145,19-(i/4)*101,129,89,C("C6E4D9"),Lagoon);
                a.strains[i]=ImageOf(b.transform,"Cutting",0,11,62,62,Color.white,Coral(4));
                a.cells[i]=Inky(b.transform,"",0,-26,116,31,17,Lagoon,true);
            }
            Inky(center,"已培育的品种",0,-165,550,41,22,Lagoon,true,TextAnchor.MiddleLeft);
            a.offspring=new Button[6];a.outputs=new Image[6];
            for(int i=0;i<6;i++)
            {
                var b=a.offspring[i]=Key(center,"Colony "+i,null,(i-2.5f)*96,-239,83,85,C("F1DBAA"),Lagoon);
                a.outputs[i]=ImageOf(b.transform,"Flower",0,0,70,72,Color.white,Coral(i+4));
            }
            a.tray.SetActive(false);
        }
        static void CleanArt(Transform root)
        {
            var list=root.GetComponentsInChildren<Transform>(true).Where(i=>i.name.StartsWith("Pearl • ")).ToArray();
            foreach(var child in list)if(child)Object.DestroyImmediate(child.gameObject);
        }
        static void AddTrim(RectTransform r,Color paper,float corner=25)
        {
            if(!r)return;
            var bg=r.GetComponent<Image>();
            if(bg)bg.color=Color.clear;
            var inset=Cut(r,"Pearl • Stationery",0,0,0,0,paper,corner);
            inset.anchorMin=Vector2.zero;inset.anchorMax=Vector2.one;
            inset.SetAsFirstSibling();
            inset.GetComponent<CovePaper>().pressedEdge=true;
        }
        static void Ornament(RectTransform parent,int n,float x,float y,float diameter,float ax,float ay)
        {
            var brush=Sketch(parent,n,x,y,diameter);
            brush.name="Pearl • Art";Pin(brush.rectTransform,ax,ay);
        }
        static void BindFerry()
        {
            using var contents=new PrefabUtility.EditPrefabContentsScope(Root+"Prefabs/UI/ArrivalInterface.prefab");
            var root=contents.prefabContentsRoot;
            CleanArt(root.transform);
            RectTransform Pane(string key)=>root.GetComponentsInChildren<RectTransform>(true).First(x=>x.name==key);
            var f=Pane("Archipelago");
            var print=f.GetComponent<FerryPrint>();
            if(!print)print=f.gameObject.AddComponent<FerryPrint>();
            var chart=Pane("Chart surface");
            var paper=Pane("Island detail");
            var image=Print("Harbours");
            var dock=Layer(chart,"Pearl • Harbours");
            var background=Layer(dock,"Waves").gameObject;
            background.AddComponent<CanvasRenderer>();
            var water=background.AddComponent<SeaChartWash>();water.harbours=print;
            water.raycastTarget=false;water.color=C("1F858F79");
            var rose=Sketch(dock,12,83,106,126);Pin(rose.rectTransform,0,0);
            print.mounts=new RectTransform[4];print.tickets=new Image[4];print.tags=new Text[4];print.islands=new RawImage[4];
            for(int i=0;i<4;i++)
            {
                var mount=print.mounts[i]=Box(dock,"Anchorage "+i,0,0,162,152);
                var island=print.islands[i]=Box(mount,"Island",0,0,142,122).gameObject.AddComponent<RawImage>();
                island.texture=image;island.raycastTarget=false;
                var ticket=Cut(mount,"Sign",0,-61,168,36,Dusk,18);
                print.tickets[i]=ticket.GetComponent<Image>();
                print.tags[i]=Inky(ticket,"",0,0,160,32,17,Shell,true);
            }
            var labels=paper.GetComponentsInChildren<Text>(true).Where(x=>x.transform.parent==paper).OrderByDescending(x=>x.rectTransform.anchoredPosition.y).ToArray();
            var go=paper.Find("Travel").GetComponent<RectTransform>();
            var fold=paper.Find("Fold details").GetComponent<RectTransform>();
            var preview=paper.Find("Preview island").GetComponent<RectTransform>();
            paper.sizeDelta=new Vector2(338,536);
            paper.anchoredPosition=new Vector2(-192,0);
            AddTrim(paper,Shell,34);
            print.postcard=Box(paper,"Pearl • Sketch",0,155,214,186).gameObject.AddComponent<RawImage>();
            print.postcard.texture=image;print.postcard.raycastTarget=false;
            labels[0].rectTransform.anchoredPosition=new Vector2(0,39);labels[0].fontStyle=FontStyle.Bold;
            labels[0].alignment=TextAnchor.MiddleCenter;labels[0].fontSize=26;labels[0].color=Lagoon;
            labels[1].rectTransform.anchoredPosition=new Vector2(0,-71);
            labels[1].rectTransform.sizeDelta=new Vector2(284,102);
            labels[1].resizeTextForBestFit=true;labels[1].resizeTextMinSize=14;labels[1].resizeTextMaxSize=18;
            labels[2].rectTransform.anchoredPosition=new Vector2(0,-151);
            labels[2].alignment=TextAnchor.MiddleCenter;labels[2].color=C("955C27");
            print.promise=Inky(paper,"",0,0,303,36,19,Leaf,true);
            print.promise.name="Pearl • Destination";
            go.anchoredPosition=new Vector2(61,-212);go.sizeDelta=new Vector2(154,56);
            fold.anchoredPosition=new Vector2(132,228);
            preview.anchoredPosition=new Vector2(-87,-212);preview.sizeDelta=new Vector2(104,56);
            AddTrim(Pane("Chart header"),Dusk);
            var money=Pane("Balance");
            if(money.GetComponent<Text>() is Text moneyLabel)
            {
                moneyLabel.alignment=TextAnchor.MiddleCenter;moneyLabel.color=Shell;moneyLabel.fontStyle=FontStyle.Bold;
                var ribbon=Cut(f,"Pearl • Budget",0,0,235,45,Dusk,22);
                Pin(ribbon,1,1);ribbon.anchoredPosition=money.anchoredPosition;
                ribbon.SetSiblingIndex(money.GetSiblingIndex());
            }
            else AddTrim(money,Dusk);
            AddTrim(Pane("Linen cover"),C("875635"),29);
            AddTrim(Pane("Contents"),C("F4E4BB"),22);
            AddTrim(Pane("Page"),Shell,22);
            Ornament(Pane("Contents"),13,-102,-68,101,1,1);
            Ornament(Pane("Page"),14,-77,-76,92,1,1);
            AddTrim(Pane("Postcard"),Shell);
            Ornament(Pane("Postcard"),8,17,-20,97,0,1);
            AddTrim(Pane("Preset catalog"),Shell);
            Ornament(Pane("Preset catalog"),1,-128,-21,88,1,1);
        }
        static void TrimScene()
        {
            var all=Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            foreach(var rt in all)
            {
                if(!rt || !rt.parent)continue;
                switch(rt.name)
                {
                    case "Pause stationery":
                        CleanArt(rt);AddTrim(rt,Shell,26);Ornament(rt,9,0,59,151,.5f,1);break;
                    case "Display settings":
                        CleanArt(rt);AddTrim(rt,Shell);Ornament(rt,14,62,-39,90,0,1);break;
                    case "Review details":
                        CleanArt(rt);AddTrim(rt,Shell);Ornament(rt,14,-40,22,112,1,1);break;
                    case "Swimming Minimap":
                        rt.anchoredPosition=new Vector2(rt.anchoredPosition.x,-315);break;
                    case "Island information":
                        CleanArt(rt);AddTrim(rt,Lagoon,28);Ornament(rt,12,-132,-141,175,1,1);break;
                    case "Item catalog":
                        if(rt.parent.name=="Catalog dock"){CleanArt(rt);AddTrim(rt,Shell,22);}break;
                    case "Panel":
                        if(rt.parent.name=="Construction List"){CleanArt(rt);AddTrim(rt,Shell);}break;
                }
            }
        }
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
        static Color Lagoon=>C("105758"); static Color Shell=>C("FFF5D9"); static Color Mango=>C("FFCD69"); static Color Leaf=>C("117D74"); static Color Dusk=>C("073A43E8");
        static Texture2D souvenirs;
        static Texture2D Print(string name)
        {
            var path=Root+"Art/UI/Port/"+name+".png";
            var i=(TextureImporter)AssetImporter.GetAtPath(path);
            if(i.mipmapEnabled||i.textureCompression!=TextureImporterCompression.Uncompressed||!i.npotScale.Equals(TextureImporterNPOTScale.None))
            {
                i.npotScale=TextureImporterNPOTScale.None;
                i.textureCompression=TextureImporterCompression.Uncompressed;
                i.alphaIsTransparency=true;i.mipmapEnabled=false;
                i.maxTextureSize=2048;i.wrapMode=TextureWrapMode.Clamp;
                i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static RectTransform Layer(Transform p,string name)
        {
            var t=Box(p,name,0,0,0,0);t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
            return t;
        }
        static RectTransform Cut(Transform p,string name,float x,float y,float w,float h,Color tint,float corner=20,bool block=false)
        {
            var t=Box(p,name,x,y,w,h);
            var img=t.gameObject.AddComponent<CovePaper>();
            img.corner=corner;img.color=tint;img.raycastTarget=block;img.pressedEdge=block;
            return t;
        }
        static RawImage Sketch(Transform parent,int index,float x,float y,float size)
        {
            var img=Box(parent,"Watercolour",x,y,size,size).gameObject.AddComponent<RawImage>();
            img.texture=souvenirs;img.raycastTarget=false; PortView.Paint(img,index);
            return img;
        }
        static Text Inky(Transform p,string s,float x,float y,float w,float h,int font, Color ink,bool bold=false,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var t=Label(p,s,x,y,w,h,font,ink,align);
            if(bold)t.fontStyle=FontStyle.Bold;
            t.resizeTextForBestFit=true;t.resizeTextMinSize=Mathf.Min(15,font);t.resizeTextMaxSize=font;
            return t;
        }
        static Button Key(Transform p,string name,string label,float x,float y,float w,float h,Color bg,Color fg,int size=21,int icon=-1)
        {
            var r=Cut(p,name,x,y,w,h,bg,Mathf.Min(24,h*.5f),true);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            var c=b.colors;c.colorMultiplier=1;c.highlightedColor=C("FFE3AF");c.pressedColor=C("E6B578");c.disabledColor=C("ADBBBCC8");b.colors=c;
            if(icon>=0)Sketch(r,icon,-w/2+h*.56f,1,h*.94f);
            var dx=icon>=0?h*.44f:0;
            if(label!=null)Inky(r,label,dx,0,w-dx*2-14,h-2,size,fg,true);
            return b;
        }
        static Image Meter(Transform p,float y,float width,Color bg,Color fg)
        {
            var rail=Cut(p,"Track",0,y,width,9,bg,5);
            var portion=ImageOf(rail,"Progress",0,0,width-4,6,fg);
            portion.type=Image.Type.Filled;portion.fillMethod=Image.FillMethod.Horizontal;
            portion.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            return portion;
        }
        public static void AuthorTitleModes(PortView port)
        {
            var title=port.resume.transform.parent;
            if(!port.normalMode)port.normalMode=Key(title,"Normal mode","普通模式",-81,-58,150,60,Lagoon,Shell,23);
            if(!port.creativeMode)port.creativeMode=Key(title,"Creative mode","创造模式",81,-58,150,60,Shell,Lagoon,23);
        }

        public static void AuthorTitleReset(PortView port)
        {
            var title=port.title;
            if(title.GetComponent<TitleSaveReset>())return;
            var reset=title.AddComponent<TitleSaveReset>();
            reset.open=Key(title.transform,"Clear save","清空存档",-138,72,188,62,Dusk,Shell,23);
            Pin((RectTransform)reset.open.transform,1,0);

            var shade=Layer(title.transform,"Clear save confirmation");
            reset.dialog=shade.gameObject;
            shade.gameObject.AddComponent<Image>().color=C("082B369C");
            var card=Cut(shade,"Paper",0,0,680,332,Shell,36);
            Inky(card,"清空存档？",0,99,600,52,36,Lagoon,true);
            reset.message=Inky(card,"",0,12,606,100,25,Ink);
            reset.cancel=Key(card,"Cancel reset","取消",-142,-95,256,72,Lagoon,Shell,26);
            reset.confirm=Key(card,"Confirm reset","确认清空",142,-95,256,72,C("A74029"),Shell,26);
            reset.dialog.SetActive(false);
        }

        static void AuthorPort(HolidayView v)
        {
            var table=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Runtime/SpecialItems/UnderseaRestaurant/DiningTable.prefab");
            if(!table.GetComponent<SupperTable>())
            {
                string file=AssetDatabase.GetAssetPath(table);
                using var asset=new PrefabUtility.EditPrefabContentsScope(file);
                asset.prefabContentsRoot.AddComponent<SupperTable>();
            }
            souvenirs=Print("Souvenirs");
            var a=v.port=v.gameObject.AddComponent<PortView>();
            a.workshop=Print("Workshop");
            a.subjects=souvenirs;
            var t=Layer(v.transform,"Arrival illustration");a.title=t.gameObject;
            var splash=Layer(t,"Water villa").gameObject.AddComponent<RawImage>();splash.texture=Print("Arrival");
            var cover=splash.gameObject.AddComponent<AspectRatioFitter>();cover.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio=(float)splash.texture.width/splash.texture.height;
            var title=Box(t,"Pearl Tide",0,0,565,630);Pin(title,.255f,.5f);
            var logo=Inky(title,"拾光群岛",0,106,560,142,110,Lagoon,true);
            logo.gameObject.AddComponent<Outline>().effectColor=Shell;
            logo.GetComponent<Outline>().effectDistance=new Vector2(3,-3);
            logo.gameObject.AddComponent<Shadow>().effectColor=C("16373DA1");
            logo.GetComponent<Shadow>().effectDistance=new Vector2(2,-5);
            var banner=Cut(title,"Nameplate",4,16,318,43,Lagoon,22);
            Inky(banner,"P E A R L     T I D E",0,0,300,40,23,Shell,true);
            Sketch(title,8,-203,172,102).rectTransform.localEulerAngles=new Vector3(0,0,14);
            a.resume=Key(title,"Resume","启程去海边",0,-144,312,80,Mango,Lagoon,29,0);
            a.map=Key(title,"Island chart","挑选岛屿",0,-244,312,76,Shell,Lagoon,27,12);
            AuthorTitleModes(a);
            AuthorTitleReset(a);
            t.gameObject.SetActive(false);

            var f=Layer(v.transform,"A day on the island");a.field=f.gameObject;
            var day=Cut(f,"Ferry timetable",173,-64,304,85,Dusk,37);Pin(day,0,1);
            Sketch(day,9,-112,6,90);
            a.place=Inky(day,"",28,19,195,32,23,Shell,true,TextAnchor.MiddleLeft);
            a.funds=Inky(day,"",28,-13,195,30,18,Mango,true,TextAnchor.MiddleLeft);
            a.clock=Meter(day,-34,185,C("52887F"),Mango);a.clock.transform.parent.GetComponent<RectTransform>().anchoredPosition+=Vector2.right*25;
            var strip=Box(f,"Satchel charms",-264,-67,510,114); Pin(strip,1,1);
            string[] labels={"心愿 H","育苗","手记 I","海图 N","改造 B"};
            a.belt=new Button[7];
            for(int i=0;i<5;i++)
            {
                var b=a.belt[i]=Key(strip,"Charm "+i,null,(i-2)*95,6,77,77,Shell,Lagoon);
                Sketch(b.transform,new[]{13,2,14,12,1}[i],0,1,69);
                var ribbon=Cut(b.transform,"Ribbon",0,-39,86,28,Dusk,14);
                Inky(ribbon,labels[i],0,1,85,28,17,Shell,true);
            }
            a.belt[5]=Key(f,"Browse homes","预设屋", -72,-162,114,39,Dusk,Shell,17,0);
            a.belt[6]=Key(f,"Local map","地图 M", -198,-162,118,39,Dusk,Shell,17,9);
            Pin((RectTransform)a.belt[5].transform,1,1); Pin((RectTransform)a.belt[6].transform,1,1);
            a.returnToBeach=Key(f,"Walk here","漫游 V", -200,-65,176,66,Mango,Lagoon,22,9);
            Pin((RectTransform)a.returnToBeach.transform,.5f,1);
            a.returnToBeach.GetComponent<RectTransform>().anchoredPosition=new Vector2(-100,-66);
            a.returnToBeach.gameObject.AddComponent<WalkSpawnDrag>();
            a.workTickets=Key(f,"Work tickets","待建 J",100,-66,176,66,Shell,Lagoon,22,1);
            Pin((RectTransform)a.workTickets.transform,.5f,1);
            var task=Cut(f,"Pinned postcard",199,-211,350,144,C("FFF5D9F3"),26,true);Pin(task,0,1);a.task=task.gameObject;
            a.sticker=Sketch(task,13,-130,43,75);
            a.taskName=Inky(task,"",-3,39,185,39,23,Lagoon,true,TextAnchor.MiddleLeft);
            a.taskHint=Inky(task,"",0,-12,305,56,19,Lagoon,false,TextAnchor.MiddleLeft);
            a.nextHint=Inky(task,"",0,-49,305,30,16,C("99602B"),true,TextAnchor.MiddleLeft);
            a.prompt=task.gameObject.AddComponent<Button>();a.prompt.targetGraphic=task.GetComponent<Image>();
            a.minimize=Key(f,"Fold","－",342,-169,42,42,Leaf,Shell,22);Pin((RectTransform)a.minimize.transform,0,1);
            var pin=Box(f,"Reef marker",0,0,250,75);a.target=pin;a.bubble=pin.gameObject;
            var buoy=Cut(pin,"Marker",0,9,250,56,Dusk,26);
            a.stamp=Sketch(buoy,2,-100,6,62);
            a.bubbleLabel=Inky(buoy,"",23,3,185,41,20,Shell,true);
            a.progress=Meter(buoy,-18,163,C("4A8278"),Mango);
            Inky(pin,"▼",0,-30,80,36,23,Shell,true);
            a.bubble.SetActive(false);
            f.gameObject.SetActive(false);

            var bench=Layer(v.transform,"Renovation");a.bench=bench.gameObject;
            var tag=Cut(bench,"Work order",162,-51,280,64,Dusk,32);Pin(tag,0,1);
            Sketch(tag,1,-108,0,72);
            a.cost=Inky(tag,"",25,0,207,51,21,Shell,true);
            var commands=Box(bench,"History",-310,-50,580,66); Pin(commands,1,1);
            a.undo=Key(commands,"Undo","撤销",-218,0,103,55,Shell,Lagoon);
            a.redo=Key(commands,"Redo","重做",-104,0,103,55,Shell,Lagoon);
            a.cabinet=Key(commands,"All tools","精细工具",28,0,139,55,Leaf,Shell);
            a.commit=Key(commands,"Done","保存并漫游",192,0,166,56,Mango,Lagoon);
            var info=Cut(bench,"Selection",0,200,726,79,Dusk,30);Pin(info,.5f,0);
            a.detail=info.gameObject;
            a.subject=Sketch(info,0,-315,5,86);
            a.focus=Inky(info,"",-7,16,515,38,24,Shell,true,TextAnchor.MiddleLeft);
            a.summary=Inky(info,"",11,-17,555,32,19,C("E0EED9"),false,TextAnchor.MiddleLeft);
            a.quitTask=Key(info,"Back","返回",299,0,101,46,Shell,Lagoon,19);
            var shelf=Cut(bench,"Tools",0,87,972,121,Dusk,32,true);Pin(shelf,.5f,0);
            a.shelf=shelf.gameObject;a.actions=new Button[8];a.verbs=new Text[8];a.drawings=new RawImage[8];
            for(int i=0;i<a.actions.Length;i++)
            {
                var tile=a.actions[i]=Key(shelf,"Action "+i,null,0,0,121,104,Shell,Lagoon);
                a.drawings[i]=Sketch(tile.transform,i,0,17,69);
                a.verbs[i]=Inky(tile.transform,"",0,-32,115,34,19,Lagoon,true);
            }
            Gallery(a);
            a.bench.SetActive(false);
            var small=Box(v.transform,"Workshop guide",0,-48,692,64); Pin(small,.5f,1);a.full=small.gameObject;
            Cut(small,"Band",0,0,692,62,Dusk,31);
            a.fullTip=Inky(small,"",-79,0,488,58,19,Shell,true);
            a.advancedBack=Key(small,"Back","返回改造",259,0,145,48,Mango,Lagoon,19);
            ApplyWorkshopLayout(a);
            HouseStrip(a);
            a.full.SetActive(false);
            var toast=(RectTransform)v.notice.transform;toast.SetAsLastSibling();
            ColorToast(v);
            v.grid.transform.SetAsLastSibling();
            TravelBook(v,a);
            BindFerry();
            TrimScene();
            v.book.transform.SetAsLastSibling();
        }
        static void ColorToast(HolidayView v)
        {
            var background=v.notice.GetComponent<Image>();
            background.color=Color.clear;
            var paper=Cut(v.notice.transform,"Message",0,0,535,100,Dusk,40);paper.SetAsFirstSibling();
            v.notice.transform.GetChild(1).gameObject.SetActive(false);
            Sketch(v.notice.transform,13,-219,0,80);
        }

        static void TravelBook(HolidayView v,PortView a)
        {
            var f=v.book.transform;
            UnityEngine.Object.DestroyImmediate(f.GetChild(0).gameObject);
            var tab=Box(f,"Field journal",0,-25,1030,515);
            a.journal=tab.gameObject;
            NurseryTray(a,f);
            Cut(tab,"Leather",0,-7,1032,530,C("7B4828"),47,true);
            Cut(tab,"Edges",0,-2,1024,525,C("D9AE73"),44,true);
            Cut(tab,"Ivory",0,5,1014,521,Shell,42,true);
            var left=Cut(tab,"Illustration",-322,6,372,520,C("D2EAD7"),42);
            Cut(left,"Inner margin",176,0,22,520,C("CEDFC6"),1);
            v.tabs=new Button[4];
            for(int i=0;i<4;i++)
            {
                var x=-417+i*209;
                var z=v.tabs[i]=Key(tab,"Bookmark "+i,new[]{"岛上漫步","客人来信","珊瑚苗圃","渡船航线"}[i],x,299,192,78,Leaf,Shell,22,new[]{0,13,2,12}[i]);
                z.transform.SetAsFirstSibling();
            }
            v.close=Key(tab,"Leave","×",458,227,55,55,Lagoon,Shell,30);
            v.byline=Inky(left,"",-2,205,340,44,21,Lagoon,true);
            a.wish=Sketch(left,0,-3,24,246);
            v.art=ImageOf(left,"Specimen",0,26,215,215,Color.white,Coral(0));
            v.artworkTitle=Inky(left,"",0,-125,310,46,22,Lagoon,true);
            var pouch=Cut(left,"Purse",-4,-198,237,58,Lagoon,28);
            ImageOf(pouch,"Shell",-83,0,34,34,Mango,Icon("Coin"));
            v.wallet=Inky(pouch,"",20,0,177,46,23,Mango,true);
            var sheet=Box(tab,"Letter",172,0,555,470);
            v.headline=Inky(sheet,"",-24,188,490,62,35,Lagoon,true,TextAnchor.MiddleLeft);
            ImageOf(sheet,"Ink line",0,141,532,2,C("E6CE9D"));
            v.body=Inky(sheet,"",0,14,532,217,23,C("305155"),false,TextAnchor.UpperLeft);
            v.body.lineSpacing=1.12f;
            v.foot=Inky(sheet,"",0,-112,537,42,18,C("925432"),true,TextAnchor.MiddleLeft);
            v.primary=Key(sheet,"Accept","",135,-189,255,65,Leaf,Shell,23);
            v.extra=Key(sheet,"Extra","",-140,-189,249,65,Mango,Lagoon,22);
            v.action=v.primary.GetComponentInChildren<Text>();v.other=v.extra.GetComponentInChildren<Text>();
            var row=Box(sheet,"Collection",0,-49,541,99);
            a.nursery=row.gameObject;a.samples=new Button[4];a.specimens=new Image[4];
            for(int i=0;i<4;i++)
            {
                var slot=a.samples[i]=Key(row,"Strain "+i,null,(i-1.5f)*131,0,112,88,C("E5D7B9"),Lagoon);
                a.specimens[i]=ImageOf(slot.transform,"Cutting",0,0,78,76,Color.white,Coral(i));
            }
            a.growth=Meter(left,-155,234,C("95BFB0"),Leaf);
            a.growth.transform.parent.gameObject.SetActive(false);
        }
    }
}
