using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace CoralBayNext.Presentation
{
    public sealed partial class HouseEditorUI
    {
        HouseMaterialPalette palette;
        HouseColorPicker colorPicker;
        Text valueLabel;
        readonly List<Button> materialCards=new(), surfaceTabs=new(), paints=new();
        readonly Dictionary<string,Sprite> sampleSprites=new();
        HouseMaterialSlot[] slots=Array.Empty<HouseMaterialSlot>();
        string slotId, materialBlock;
        ActionTab previousMaterialTab;
        bool wheelOpen;
        HouseBlockView previewRoom;
        HouseBlockNode previewNode;
        static readonly Color Rim=new Color32(190,180,153,255), PaperFace=new Color32(246,237,215,255),
            SeaInk=new Color32(43,90,84,255), SelectedFace=new Color32(219,232,214,255);
        static readonly (string name,Color32 color)[] Pigments={
            ("贝壳白",new Color32(239,225,195,255)), ("沙金",new Color32(215,177,112,255)),
            ("珊瑚红",new Color32(195,112,85,255)), ("棕榈绿",new Color32(123,145,111,255)),
            ("潟湖青",new Color32(90,153,151,255)), ("海蓝",new Color32(86,116,145,255)),
            ("炭灰",new Color32(80,79,76,255))
        };

        Sprite Sample(string id)
        {
            if(!sampleSprites.TryGetValue(id,out var sprite))
                sampleSprites[id]=sprite=Resources.Load<Sprite>("HouseFinishSamples/"+id);
            return sprite;
        }

        void BindMaterialPicker()
        {
            palette=replacementPanel.GetComponent<HouseMaterialPalette>();
            IslandBuildingEditor.Caption(palette.materialEntry,"材质与配色");
            var brush=BuildActionIcon.Stamp(palette.materialEntry.transform,"画笔",Vector2.one*.5f,Vector2.zero,47);
            brush.sprite=Sample("brush");
            palette.materialEntry.gameObject.AddComponent<IconButtonCaption>().Bind(brush,palette.materialEntry.GetComponentInChildren<Text>(true));
            palette.materialEntry.onClick.AddListener(ToggleMaterialPage);
            palette.materialBack.gameObject.SetActive(false);
            palette.materialSearch.gameObject.SetActive(false);
            palette.noMaterials.gameObject.SetActive(false);
            var go=new GameObject("调色轮",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseColorPicker));
            go.transform.SetParent(palette.materialPage,false);
            colorPicker=go.GetComponent<HouseColorPicker>();
            valueLabel=Instantiate(palette.materialHeading,palette.materialPage,false);
            valueLabel.text="明度";
            valueLabel.fontSize=15;
            valueLabel.raycastTarget=false;
            palette.materialHeading.fontSize=16;
            palette.materialHeading.raycastTarget=false;
            for(int i=0;i<Pigments.Length+2;i++)
            {
                int index=i;
                string name=i==0 ? "恢复材质原色" : i==Pigments.Length+1 ? "自定义颜色" : Pigments[i-1].name;
                var button=CreateSampleButton(palette.materialPage,name,true);
                button.onClick.AddListener(()=>ChoosePaint(index));
                paints.Add(button);
            }
            palette.materialPage.gameObject.SetActive(false);
        }

        Button CreateSampleButton(Transform parent,string name,bool pigment)
        {
            var button=IslandBuildingEditor.PaperButton(palette.materialCardTemplate,parent,name,null);
            button.transition=Selectable.Transition.ColorTint;
            button.image.sprite=Sample(pigment ? "pigment" : "card");
            button.image.type=pigment ? Image.Type.Simple : Image.Type.Sliced;
            var face=button.transform.Find("色样").GetComponent<Image>();
            face.sprite=button.image.sprite;
            face.type=button.image.type;
            face.raycastTarget=false;
            var r=face.rectTransform;
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=Vector2.one*.5f;
            r.offsetMin=Vector2.one*2;r.offsetMax=-Vector2.one*2;
            var icon=BuildActionIcon.Stamp(button.transform,"样片",Vector2.one*.5f,Vector2.zero,pigment ? 26 : 68);
            icon.sprite=Sample("pigment");
            button.gameObject.AddComponent<IconButtonCaption>().Bind(icon,button.GetComponentInChildren<Text>(true));
            return button;
        }

        void ChoosePaint(int index)
        {
            if(index==paints.Count-1)
            {
                wheelOpen=!wheelOpen;
                if(ScopeOpen)RefreshScopePicker();else RefreshBuildingMode();
                return;
            }
            ApplyColor(index==0 ? (Color?)null : (Color)Pigments[index-1].color);
        }

        void ApplyColor(Color? color)
        {
            if(ScopeOpen)
            {
                string tint=color.HasValue?ColorUtility.ToHtmlStringRGB(color.Value):"";
                ApplyScope(new Dictionary<string,string>{{"color."+slotId,tint}});return;
            }
            if(activeTab!=ActionTab.Materials || slotId==null || selectedStructureId!=materialBlock ||
                owner.Session.Document.Find(materialBlock) is not HouseBlockNode block)return;
            string hex=color.HasValue ? ColorUtility.ToHtmlStringRGB(color.Value) : null;
            if(block.surfaceColors.GetValueOrDefault(slotId)==hex)return;
            string id=block.id,slot=slotId;
            owner.Session.Execute("调整材质颜色",doc=>
            {
                var target=(HouseBlockNode)doc.Require(id);
                if(hex==null)target.surfaceColors.Remove(slot);
                else target.surfaceColors[slot]=hex;
            });
            RefreshBuildingMode();
        }

        void PreviewColor(Color? color)
        {
            if(ScopeOpen)return;
            if(!color.HasValue)
            {
                if(previewRoom && owner && owner.Session!=null && owner.Session.Document.Find(previewNode.id) is HouseBlockNode saved)
                    previewRoom.SyncFinishes(saved);
                previewRoom=null;previewNode=null;
                return;
            }
            if(!previewRoom)
            {
                if(owner.Session.Document.Find(materialBlock) is not HouseBlockNode block ||
                    !owner.TryGetNodeObject(block.id,out var root))return;
                previewRoom=root.GetComponentInChildren<HouseBlockView>();
                if(!previewRoom)return;
                previewNode=(HouseBlockNode)block.Copy();
            }
            previewNode.surfaceColors[slotId]=ColorUtility.ToHtmlStringRGB(color.Value);
            previewRoom.SyncFinishes(previewNode);
        }

        void SetMaterialSlot(string id)
        {
            PreviewColor(null);
            slotId=id;wheelOpen=false;
            palette.materialScroll.StopMovement();
            palette.materialScroll.content.anchoredPosition=Vector2.zero;
            if(ScopeOpen)RefreshScopePicker();else RefreshBuildingMode();
        }
        void ToggleMaterialPage()
        {
            if(activeTab==ActionTab.Materials)
            {
                PreviewColor(null);
                activeTab=previousMaterialTab;wheelOpen=false;
            }
            else
            {
                previousMaterialTab=activeTab;activeTab=ActionTab.Materials;
            }
            RefreshBuildingMode();
        }
        void BackFromMaterials()
        {
            if(wheelOpen){wheelOpen=false;RefreshBuildingMode();}
            else ToggleMaterialPage();
        }
        static string ChoiceName(RoofMaterialOption option)=>string.IsNullOrWhiteSpace(option.displayName) ? option.id : option.displayName;
        static string SlotName(HouseMaterialSlot slot)=>string.IsNullOrWhiteSpace(slot.displayName) ? slot.id : slot.displayName;

        int PresentMaterialPicker(HouseBlockDefinition definition,HouseBlockNode block,bool visible)
        {
            slots=visible && definition ? definition.MaterialSlots().Where(s=>s.Choices.Any()).ToArray() : Array.Empty<HouseMaterialSlot>();
            bool available=slots.Length>0,open=available && activeTab==ActionTab.Materials;
            palette.materialEntry.gameObject.SetActive(available);
            palette.materialPage.gameObject.SetActive(open);
            int width=available ? 112 : 165;
            IslandBuildingEditor.TopLeft(adjustTab,20,64,width,42);
            IslandBuildingEditor.TopLeft(replaceTab,available ? 139 : 195,64,width,42);
            if(!available)return 170;
            IslandBuildingEditor.TopLeft(palette.materialEntry,258,64,112,42);
            palette.materialEntry.image.color=open ? selectedFill : idleFill;
            if(!open)return 170;
            if(materialBlock!=block.id || !slots.Any(s=>s.id==slotId))
            {
                PreviewColor(null);
                materialBlock=block.id;
                if(!slots.Any(s=>s.id==slotId))SetMaterialSlot(slots[0].id);
            }
            int height=DrawMaterialChoices(block);
            IslandBuildingEditor.TopLeft(palette.materialPage,20,118,350,height);
            return 132+height;
        }

        int DrawMaterialChoices(HouseBlockNode block)
        {
            var slot=slots.First(s=>s.id==slotId);
            var finish=slot.Resolve(block.MaterialId(slot.id));
            PresentSurfaceTabs(slot);
            var choices=slot.Choices.ToArray();
            int rows=(choices.Length+2)/3,visibleRows=Math.Min(3,rows);
            for(int i=0;i<choices.Length;i++)PresentSample(i,slot,choices[i],finish,block.id);
            for(int i=choices.Length;i<materialCards.Count;i++)materialCards[i].gameObject.SetActive(false);
            int height=visibleRows*62;
            var scroll=palette.materialScroll;
            float offset=scroll.content.anchoredPosition.y;
            IslandBuildingEditor.TopLeft(scroll,0,46,338,height);
            IslandBuildingEditor.TopLeft(scroll.content,0,0,338,rows*62);
            scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,rows*62-height));
            scroll.vertical=rows>visibleRows;
            scroll.verticalScrollbar.gameObject.SetActive(scroll.vertical);
            IslandBuildingEditor.TopLeft(scroll.verticalScrollbar,340,46,8,height);
            int bottom=48+height;
            palette.materialHeading.text=ChoiceName(finish);
            IslandBuildingEditor.TopLeft(palette.materialHeading,2,bottom,330,24);
            bottom+=27;
            var color=finish.ColorFor(block,slot.id);
            PresentPaints(block,slot,finish,color,bottom);
            bottom+=42;
            colorPicker.gameObject.SetActive(wheelOpen);
            valueLabel.gameObject.SetActive(wheelOpen);
            if(wheelOpen)
            {
                colorPicker.Present(block.id+"/"+slot.id+"/"+finish.id,color,PreviewColor,ApplyColor);
                IslandBuildingEditor.TopLeft(colorPicker,0,bottom,338,124);
                IslandBuildingEditor.TopLeft(valueLabel,148,bottom+17,120,24);
                bottom+=124;
            }
            return bottom;
        }

        void PresentSurfaceTabs(HouseMaterialSlot current)
        {
            float step=350f/slots.Length;
            for(int i=0;i<slots.Length;i++)
            {
                var slot=slots[i];
                if(i==surfaceTabs.Count)
                    surfaceTabs.Add(IslandBuildingEditor.PaperButton(palette.materialBack,palette.materialPage,"部位",null));
                var tab=surfaceTabs[i];
                tab.gameObject.SetActive(true);
                string label=ScopeOpen ? slot.displayName : slot.id==HouseBlockNode.RoofSlot ? (slot.displayName=="露台铺面" ? "露台" : "屋顶") : SlotName(slot);
                IslandBuildingEditor.Caption(tab,label);
                tab.image.sprite=Sample("card");tab.image.type=Image.Type.Sliced;
                tab.image.color=slot==current ? SeaInk : PaperFace;
                var text=tab.GetComponentInChildren<Text>(true);
                text.color=slot==current ? Color.white : ink;text.fontSize=17;
                IslandBuildingEditor.TopLeft(tab,i*step,0,step-5,34);
                tab.onClick.RemoveAllListeners();tab.onClick.AddListener(()=>SetMaterialSlot(slot.id));
            }
            for(int i=slots.Length;i<surfaceTabs.Count;i++)surfaceTabs[i].gameObject.SetActive(false);
        }

        void PresentSample(int i,HouseMaterialSlot slot,RoofMaterialOption choice,RoofMaterialOption current,string blockId)
        {
            if(i==materialCards.Count)materialCards.Add(CreateSampleButton(palette.materialScroll.content,"样片",false));
            var button=materialCards[i];
            button.gameObject.SetActive(true);
            button.name=ChoiceName(choice);
            IslandBuildingEditor.Caption(button,button.name);
            IslandBuildingEditor.TopLeft(button,i%3*113,i/3*62,108,57);
            bool selected=choice.id==current.id;
            button.image.color=selected ? SeaInk : Rim;
            var face=button.transform.Find("色样").GetComponent<Image>();
            face.color=selected ? SelectedFace : PaperFace;
            var hint=button.GetComponent<IconButtonCaption>();
            var icon=(Image)hint.icon;
            icon.sprite=Sample(choice.id);
            icon.rectTransform.sizeDelta=new Vector2(84,57);
            hint.Bind(icon,button.GetComponentInChildren<Text>(true));
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(()=>
            {
                if(ScopeOpen)
                {
                    ApplyScope(new Dictionary<string,string>{{slot.id,choice.id},{"color."+slot.id,""}});return;
                }
                if(selected || activeTab!=ActionTab.Materials || selectedStructureId!=blockId || slotId!=slot.id)return;
                owner.Session.Execute("更换"+SlotName(slot)+"材质",doc=>((HouseBlockNode)doc.Require(blockId)).SetMaterial(slot.id,choice.id));
                RefreshBuildingMode();
            });
        }

        void PresentPaints(HouseBlockNode block,HouseMaterialSlot slot,RoofMaterialOption finish,Color current,int top)
        {
            bool natural=!block.surfaceColors.ContainsKey(slot.id);
            for(int i=0;i<paints.Count;i++)
            {
                var button=paints[i];
                bool wheel=i==paints.Count-1,original=i==0;
                Color pigment=wheel ? Color.white : original ? finish.DefaultColor : (Color)Pigments[i-1].color;
                bool selected=wheel ? wheelOpen : original ? natural : !natural && ((Color32)current).Equals((Color32)pigment);
                button.image.color=selected ? SeaInk : Rim;
                var face=button.transform.Find("色样").GetComponent<Image>();
                face.color=wheel ? PaperFace : pigment;
                var icon=(Image)button.GetComponent<IconButtonCaption>().icon;
                icon.sprite=wheel ? Sample("wheel") : original ? BuildActionIcon.SpriteFor(BuildActionIcon.Action.Undo) : Sample("pigment");
                icon.color=wheel || original ? Color.white : pigment;
                icon.rectTransform.sizeDelta=Vector2.one*(wheel ? 42 : original ? 18 : 21);
                IslandBuildingEditor.TopLeft(button,2+i*38,top,32,32);
            }
        }
    }
}
