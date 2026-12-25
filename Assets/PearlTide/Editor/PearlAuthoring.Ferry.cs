using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using PearlTide.Presentation;
using System.Linq;

namespace PearlTide.Editor
{
    public static partial class PearlAuthoring
    {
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
    }
}
