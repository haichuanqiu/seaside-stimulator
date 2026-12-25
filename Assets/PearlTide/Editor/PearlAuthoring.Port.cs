using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using PearlTide.Presentation;
using System.Linq;

namespace PearlTide.Editor
{
    public static partial class PearlAuthoring
    {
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
