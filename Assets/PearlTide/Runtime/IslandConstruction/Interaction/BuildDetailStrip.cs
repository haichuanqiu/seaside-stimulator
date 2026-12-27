using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    // Uses the existing workshop button template. Only the active selection owns a strip.
    internal sealed class BuildDetailStrip
    {
        readonly IslandBuildingEditor owner;
        readonly List<Button> buttons=new();
        readonly HouseBuildingHandler houses;
        readonly string[] finishes={null,"wood","plaster","limestone","travertine","pool-tile"};
        readonly string[] colors={null,"FFF8EA","E4C298","A56240","557F79","435461"};
        string id;
        int count,revision=-1;
        OutlineEditTool current;
        HouseEditorUI house;
        public BuildDetailStrip(IslandBuildingEditor editor)
        {
            owner=editor;
            houses=owner.GetComponent<HouseBuildingHandler>();
        }
        public void Hide()
        {
            if(id==null)return;
            foreach(var b in buttons)if(b)b.gameObject.SetActive(false);
            count=0;id=null;current=null;
        }

        void Add(string label,UnityEngine.Events.UnityAction action)
        {
            if(count==buttons.Count)
                buttons.Add(IslandBuildingEditor.PaperButton(owner.portUI.cabinet,owner.portUI.bench.transform,label,null));
            var b=buttons[count++];
            b.transform.SetParent(owner.portUI.bench.transform,false);
            b.interactable=true;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(action);
            IslandBuildingEditor.Caption(b,label);
            b.gameObject.SetActive(true);
            b.transform.SetAsLastSibling();
        }

        public void Refresh()
        {
            house=houses?houses.UI as HouseEditorUI:null;
            bool inHouse=house && house.BuildingMode;
            var key=inHouse?house.selectedStructureId:owner.SelectedId;
            var tool=inHouse?house.outlineTool:owner.ordinaryProperties.OutlineEditorOpen?owner.ItemShapesFeature.Outline:null;
            if(string.IsNullOrEmpty(key) || inHouse && (tool==null || house.activeTab!=HouseEditorUI.ActionTab.Edit || house.ScopeOpen || house.roomOutlineTool!=null || house.treeOpen || house.measurementsOpen))
            {Hide();return;}
            if(key==id && revision==owner.Session.Revision && current==tool)return;
            Hide();id=key;revision=owner.Session.Revision;current=tool;
            var node=owner.Session.Document.Find(key);
            if(tool!=null)
            {
                if(!tool.OpenCurve)return;
                Add("直线",()=>tool.Preset(0));
                Add("折线",()=>tool.Preset(1));
                Add("弧线",()=>tool.Preset(2));
            }
            else if(!inHouse && node is ItemNode item && item.Get<PlatformPart>() is PlatformPart platform)
                Deck(platform);
            for(int i=0;i<count;i++)
            {
                var rect=(RectTransform)buttons[i].transform;
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);
                rect.pivot=new Vector2(.5f,0);
                rect.anchoredPosition=new Vector2((i-(count-1)*.5f)*146,104);
                rect.sizeDelta=new Vector2(138,48);
            }
        }

        void Change(string label,System.Action<BuildingNode> edit)
        {
            var key=id;
            owner.Run(()=>owner.Session.Execute(label,doc=>edit(doc.Require(key))));
        }

        void Deck(PlatformPart d)
        {
            void Set(System.Action<PlatformPart> edit)=>Change("平台外观",n=>edit(((ItemNode)n).RequirePart<PlatformPart>()));
            void Style(float thickness,string finish,string color)=>Set(p=>{p.thickness=thickness;p.finish=finish;p.tint=color;});
            Add("薄木板",()=>Style(.12f,null,null));
            Add("原木",()=>Style(.24f,"wood",null));
            Add("厚白石",()=>Style(.68f,"plaster","FFFDF8"));
            Add("－  "+Mathf.RoundToInt(d.thickness*100)+" cm",()=>Set(p=>p.thickness=Mathf.Max(.08f,p.thickness-.05f)));
            Add("＋  5 cm",()=>Set(p=>p.thickness=Mathf.Min(1.5f,p.thickness+.05f)));
            Add(d.finish==null?"木板":GameText.Get("finish."+d.finish),()=>Set(p=>{
                int i=System.Array.IndexOf(finishes,p.finish);
                do{i=(i+1)%finishes.Length;}while(i!=0 && !owner.AllowsFinish(finishes[i]));
                p.finish=finishes[i];
            }));
            Add("换色",()=>Set(p=>p.tint=colors[(System.Array.IndexOf(colors,p.tint)+1)%colors.Length]));
        }
    }
}
