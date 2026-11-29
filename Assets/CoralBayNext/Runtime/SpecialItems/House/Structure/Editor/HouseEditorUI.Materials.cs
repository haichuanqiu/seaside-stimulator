using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class HouseEditorUI
    {
        HouseMaterialPalette palette;
        readonly List<Button> materialCards=new();
        HouseMaterialSlot[] slots=Array.Empty<HouseMaterialSlot>();
        string slotId, materialBlock;
        ActionTab previousMaterialTab;
        const int SearchThreshold=8;

        void BindMaterialPicker()
        {
            palette=replacementPanel.GetComponent<HouseMaterialPalette>();
            palette.materialEntry.onClick.AddListener(ToggleMaterialPage);
            palette.materialBack.onClick.AddListener(BackFromMaterials);
            palette.materialSearch.onValueChanged.AddListener(_=>{ResetMaterialScroll();RefreshBuildingMode();});
            palette.materialPage.gameObject.SetActive(false);
        }

        void ResetMaterialScroll()
        {
            palette.materialScroll.StopMovement();
            palette.materialScroll.content.anchoredPosition=Vector2.zero;
        }

        void SetMaterialSlot(string id)
        {
            slotId=id;
            palette.materialSearch.SetTextWithoutNotify("");
            ResetMaterialScroll();
            RefreshBuildingMode();
        }

        void ToggleMaterialPage()
        {
            if(activeTab==ActionTab.Materials){activeTab=previousMaterialTab;RefreshBuildingMode();return;}
            previousMaterialTab=activeTab;
            activeTab=ActionTab.Materials;
            SetMaterialSlot(slots.Length==1 ? slots[0].id : null);
        }

        void BackFromMaterials()
        {
            if(slots.Length>1 && slotId!=null)SetMaterialSlot(null);
            else ToggleMaterialPage();
        }

        static string ChoiceName(RoofMaterialOption option)=>string.IsNullOrWhiteSpace(option.displayName) ? option.id : option.displayName;
        static string SlotName(HouseMaterialSlot slot)=>string.IsNullOrWhiteSpace(slot.displayName) ? slot.id : slot.displayName;

        int PresentMaterialPicker(HouseBlockDefinition definition,HouseBlockNode block,bool visible)
        {
            slots=visible && definition ? definition.MaterialSlots().Where(s=>s.Choices.Any()).ToArray() : Array.Empty<HouseMaterialSlot>();
            bool available=slots.Any(s=>s.Choices.Skip(1).Any());
            bool open=available && activeTab==ActionTab.Materials;
            palette.materialEntry.gameObject.SetActive(available);
            palette.materialPage.gameObject.SetActive(open);
            IslandBuildingEditor.TopLeft(adjustTab,20,64,available ? 100 : 165,42);
            IslandBuildingEditor.TopLeft(replaceTab,available ? 126 : 195,64,available ? 82 : 165,42);
            if(!available)return 170;
            IslandBuildingEditor.TopLeft(palette.materialEntry,214,64,156,42);
            string caption=slots.Length==1 ? SlotName(slots[0])+" · "+ChoiceName(slots[0].Resolve(block.MaterialId(slots[0].id)))+" ›" : $"材质 · {slots.Length} 个部位 ›";
            IslandBuildingEditor.Caption(palette.materialEntry,open ? "收起材质" : caption);
            palette.materialEntry.image.color=open ? selectedFill : idleFill;
            var entryText=palette.materialEntry.GetComponentInChildren<Text>(true);
            entryText.color=open ? ink : paper;
            entryText.resizeTextForBestFit=true;
            entryText.resizeTextMinSize=12;
            entryText.resizeTextMaxSize=17;
            if(materialBlock!=block.id)
            {
                materialBlock=block.id;
                SetMaterialSlot(slots.Length==1 ? slots[0].id : null);
            }
            if(!open)return 170;

            var slot=slots.FirstOrDefault(s=>s.id==slotId);
            bool areas=slot==null;
            var choices=areas ? Array.Empty<RoofMaterialOption>() : slot.Choices.ToArray();
            bool searchable=(areas ? slots.Length : choices.Length)>SearchThreshold;
            palette.materialSearch.gameObject.SetActive(searchable);
            if(palette.materialSearch.placeholder is Text placeholder)placeholder.text=areas ? "搜索部位" : "搜索材质";
            string query=searchable ? palette.materialSearch.text.Trim() : "";
            palette.materialHeading.text=areas ? "选择部位" : SlotName(slot)+"材质";
            IslandBuildingEditor.TopLeft(palette.materialHeading,0,0,230,32);
            palette.materialBack.gameObject.SetActive(!areas && slots.Length>1);
            int index=0;
            bool Matches(string name)=>name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
            if(areas)
            {
                foreach(var area in slots)
                {
                    var current=area.Resolve(block.MaterialId(area.id));
                    var name=SlotName(area)+"  ·  "+ChoiceName(current);
                    if(!Matches(name))continue;
                    bool editable=area.Choices.Skip(1).Any();
                    MaterialCard(index++,true,name+(editable ? "  ›" : ""),current,false,editable,()=>SetMaterialSlot(area.id));
                }
            }
            else
            {
                var current=slot.Resolve(block.MaterialId(slot.id));
                foreach(var choice in choices)
                {
                    if(!Matches(ChoiceName(choice)))continue;
                    bool selected=choice.id==current.id;
                    MaterialCard(index++,false,ChoiceName(choice),choice,selected,true,()=>
                    {
                        if(selected || activeTab!=ActionTab.Materials || selectedStructureId!=block.id || slotId!=slot.id)return;
                        owner.Session.Execute("更换"+SlotName(slot)+"材质",doc=>((HouseBlockNode)doc.Require(block.id)).SetMaterial(slot.id,choice.id));
                        RefreshBuildingMode();
                    });
                }
            }
            for(int i=index;i<materialCards.Count;i++)materialCards[i].gameObject.SetActive(false);
            palette.noMaterials.gameObject.SetActive(index==0);
            int rows=Math.Max(1,areas ? index : (index+1)/2);
            int top=searchable ? 80 : 39;
            int height=Math.Min(rows,5)*44;
            IslandBuildingEditor.TopLeft(palette.materialScroll,0,top,338,height);
            IslandBuildingEditor.TopLeft(palette.materialScroll.verticalScrollbar,340,top,10,height);
            palette.materialScroll.verticalScrollbar.gameObject.SetActive(rows>5);
            // Keep the scroll offset when a swatch is applied or undone.
            var offset=palette.materialScroll.content.anchoredPosition.y;
            IslandBuildingEditor.TopLeft(palette.materialScroll.content,0,0,338,rows*44);
            palette.materialScroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,rows*44-height));
            IslandBuildingEditor.TopLeft(palette.materialPage,20,118,350,top+height);
            return 132+top+height;
        }

        void MaterialCard(int index,bool area,string caption,RoofMaterialOption finish,bool selected,bool editable,UnityEngine.Events.UnityAction click)
        {
            if(index==materialCards.Count)
            {
                var card=Instantiate(palette.materialCardTemplate,palette.materialScroll.content,false);
                materialCards.Add(card);
            }
            var button=materialCards[index];
            button.gameObject.SetActive(true);
            IslandBuildingEditor.TopLeft(button,area ? 0 : index%2*171,(area ? index : index/2)*44,area ? 338 : 166,40);
            IslandBuildingEditor.Caption(button,caption+(selected ? "  ✓" : ""));
            var label=button.GetComponentInChildren<Text>(true);
            label.rectTransform.offsetMin=new Vector2(34,1);
            label.alignment=TextAnchor.MiddleLeft;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=12;
            label.resizeTextMaxSize=17;
            label.color=ink;
            button.image.color=selected ? selectedFill : new Color32(231,222,201,255);
            var swatch=button.transform.Find("色样").GetComponent<Image>();
            var mat=finish.material;
            swatch.color=mat && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat && mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.gray;
            button.interactable=editable;
            button.onClick=new Button.ButtonClickedEvent();
            button.onClick.AddListener(click);
        }
    }
}
