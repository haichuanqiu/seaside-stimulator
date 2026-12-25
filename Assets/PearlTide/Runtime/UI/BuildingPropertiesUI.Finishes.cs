using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class BuildingPropertiesUI
    {
        Button finishEntry, resetPaint, finishTemplate;
        RectTransform finishPage;
        HouseColorPicker finishWheel;
        ItemFinishView finishView;
        readonly List<Button> finishTabs=new(), finishCards=new();
        readonly List<Image> finishSamples = new();
        bool finishesOpen;
        int finishSlotIndex, finishHeight;

        void BindFinishPanel()
        {
            finishEntry=IslandBuildingEditor.PaperButton(detailsToggle,transform,GameText.Get("ui.finish"),()=>
            {
                finishesOpen=!finishesOpen;
                SetDetails(false);
                PresentActions();
            });
            var brush=BuildActionIcon.Stamp(finishEntry.transform,"Brush",Vector2.one*.5f,Vector2.zero,28);
            brush.sprite=Resources.Load<Sprite>("PearlTide/HouseFinishSamples/brush");
            finishEntry.gameObject.AddComponent<IconButtonCaption>().Bind(brush,finishEntry.GetComponentInChildren<Text>(true));
            finishPage=new GameObject("物品材质",typeof(RectTransform)).GetComponent<RectTransform>();
            finishPage.SetParent(transform,false);
            finishTemplate=IslandBuildingEditor.PaperButton(detailsToggle,finishPage,GameText.Get("HouseEditorUI.Materials.PresentSample"),null);
            finishTemplate.gameObject.SetActive(false);
            finishWheel=new GameObject("色盘",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseColorPicker)).GetComponent<HouseColorPicker>();
            finishWheel.transform.SetParent(finishPage,false);
            resetPaint=IslandBuildingEditor.PaperButton(finishTemplate,finishPage,GameText.Get("BuildingPropertiesUI.Finishes.BindFinishPanel"),()=>ChangeFinish(null,true));
            finishPage.gameObject.SetActive(false);
        }

        int FinishPanelHeight()=>finishesOpen && finishView ? finishHeight : 0;

        void PresentFinishEntry(int xPosition)
        {
            var selectedObject=owner.SelectedObject;
            finishView=selectedObject && owner.Session.Document.Find(owner.SelectedId) is ItemNode
                ? selectedObject.GetComponentInChildren<ItemFinishView>(true) : null;
            if(finishView && finishView.GetComponentInParent<NodeView>()?.transform!=selectedObject)finishView=null;
            if(!finishView)finishesOpen=false;
            finishEntry.gameObject.SetActive(finishView);
            IslandBuildingEditor.TopLeft(finishEntry,xPosition,55,42,34);
            finishPage.gameObject.SetActive(finishesOpen);
            if(!finishesOpen || owner.Session.Document.Find(owner.SelectedId) is not ItemNode item)return;
            var slots=finishView.Slots;
            finishSlotIndex=Mathf.Clamp(finishSlotIndex,0,slots.Length-1);
            for(int i=0;i<slots.Length;i++)
            {
                int index=i;
                var tab=GetFinishButton(finishTabs,i);
                StyleFinishButton(tab,slots[i].label,i==finishSlotIndex);
                float step=350f/slots.Length;
                IslandBuildingEditor.TopLeft(tab,i*step,0,Mathf.Min(90,step-4),28);
                tab.onClick.AddListener(()=>{finishSlotIndex=index;PresentActions();});
            }
            for(int i=slots.Length;i<finishTabs.Count;i++)finishTabs[i].gameObject.SetActive(false);
            string slot=slots[finishSlotIndex].id;
            item.surfaceMaterials.TryGetValue(slot,out var selected);
            var options=finishView.Options;
            for(int i=0;i<=options.Length;i++)
            {
                var option=i==0 ? null : options[i-1];
                var card=GetFinishButton(finishCards,i);
                StyleFinishButton(card,option?.displayName ?? GameText.Get("BuildingPropertiesUI.Finishes.PresentFinishEntry"),option?.id==selected);
                if (i == finishSamples.Count)
                    finishSamples.Add(BuildActionIcon.Stamp(card.transform,GameText.Get("HouseEditorUI.Materials.PresentSample"),new Vector2(0,.5f),new Vector2(13,0),17));
                var image = finishSamples[i];
                image.sprite=Resources.Load<Sprite>("PearlTide/HouseFinishSamples/"+(option?.id ?? "pigment"));
                image.color=image.sprite ? Color.white : option?.DefaultColor ?? Color.white;
                card.GetComponentInChildren<Text>(true).rectTransform.offsetMin=new Vector2(24,0);
                IslandBuildingEditor.TopLeft(card,(i%3)*116,35+(i/3)*32,110,28);
                card.onClick.AddListener(()=>ChangeFinish(option?.id,false));
            }
            for(int i=options.Length+1;i<finishCards.Count;i++)finishCards[i].gameObject.SetActive(false);
            float top=38+((options.Length+3)/3)*32;
            IslandBuildingEditor.TopLeft(finishWheel,0,top,338,124);
            IslandBuildingEditor.TopLeft(resetPaint,242,top+88,96,27);
            string id=item.id;
            var view=finishView;
            finishWheel.Present(id+"/"+slot+"/"+selected,view.Swatch(item,slot),color=>
            {
                if(!view || owner.Session?.Document.Find(id) is not ItemNode live)return;
                if(!color.HasValue){view.ApplyItem(live);return;}
                var preview=(ItemNode)live.Copy();
                preview.surfaceColors[slot]=ColorUtility.ToHtmlStringRGB(color.Value);
                view.ApplyItem(preview);
            },color=>
            {
                if(owner.SelectedId==id && color.HasValue)ChangeFinish(ColorUtility.ToHtmlStringRGB(color.Value),true);
            });
            finishHeight=(int)top+130;
            IslandBuildingEditor.TopLeft(finishPage,14,expandedActions ? 149 : 97,350,finishHeight);
        }
        Button GetFinishButton(List<Button> buttons,int i)
        {
            if(i==buttons.Count)buttons.Add(IslandBuildingEditor.PaperButton(finishTemplate,finishPage,"",null));
            var button=buttons[i];
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(true);
            return button;
        }
        static void StyleFinishButton(Button button,string caption,bool selected)
        {
            IslandBuildingEditor.Caption(button,caption);
            button.image.color=selected ? new Color32(43,90,84,255) : new Color32(240,231,210,255);
            var label=button.GetComponentInChildren<Text>(true);
            label.color=selected ? Color.white : new Color32(45,56,51,255);
            label.fontSize=15;
        }
        void ChangeFinish(string value,bool paint)
        {
            if(!finishView || owner.Session.Document.Find(owner.SelectedId) is not ItemNode item)return;
            string slot=finishView.Slots[finishSlotIndex].id;
            if((paint ? item.surfaceColors : item.surfaceMaterials).GetValueOrDefault(slot)==value &&
                (paint || !item.surfaceColors.ContainsKey(slot)))return;
            owner.Session.Execute(paint ? GameText.Get("BuildingPropertiesUI.Finishes.ChangeFinish") : GameText.Get("BuildingPropertiesUI.Finishes.ChangeFinish.2"),doc=>
            {
                var node=(ItemNode)doc.Require(item.id);
                var map=paint ? node.surfaceColors : node.surfaceMaterials;
                if(value==null)map.Remove(slot);else map[slot]=value;
                if(!paint)node.surfaceColors.Remove(slot);
            });
            PresentActions();
        }
    }
}
