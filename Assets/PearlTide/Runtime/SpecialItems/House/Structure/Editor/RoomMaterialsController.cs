using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace PearlTide.Presentation
{
    internal sealed class RoomMaterialsController
    {
        readonly HouseEditorUI _owner;
        internal RoomMaterialsController(HouseEditorUI _owner) => this._owner = _owner;

        int warmVersion;
        string warmBlock,warmSlot;
        internal void UpdateWarmup()
        {
            string target=_owner.ScopeOpen?_owner.scopeId:_owner.materialBlock;
            if((!_owner.ScopeOpen && (!_owner.BuildingMode || _owner.PlatformSelected || _owner.activeTab!=HouseEditorUI.ActionTab.Materials)) || !_owner.palette ||
                !_owner.palette.materialPage.gameObject.activeInHierarchy || string.IsNullOrEmpty(target))
            {
                if(warmBlock!=null){warmBlock=null;warmVersion++;}
                return;
            }
            if(warmBlock==target && warmSlot==_owner.slotId)return;
            if(!_owner.owner.TryGetNodeObject(_owner.ScopeOpen?_owner.scopeId:_owner.houseId,out var root))return;
            var house=root.GetComponentInChildren<HouseRoomConnectivity>(true);
            if(!house || house.IsStructureEditing==_owner.ScopeOpen)return;
            warmBlock=target;warmSlot=_owner.slotId;
            WarmPicker(house,++warmVersion,_owner.ScopeOpen);
        }
        async void WarmPicker(HouseRoomConnectivity house,int version,bool whole)
        {
            bool Valid()=>_owner && _owner.isActiveAndEnabled && house && version==warmVersion && house.IsStructureEditing!=whole &&
                _owner.palette && _owner.palette.materialPage.gameObject.activeInHierarchy;
            try
            {
                await Awaitable.NextFrameAsync();
                if(!Valid())return;
                if(whole)await house.WarmHouse(warmSlot,Valid);
                else await house.WarmFinish(warmSlot,Valid);
            }
            catch(OperationCanceledException) when(!house){}
            catch(Exception error){Debug.LogException(error);}
        }
        HouseColorPicker colorPicker;
        Text valueLabel;
        HouseEditorUI.ActionTab previousMaterialTab;
        HouseBlockView previewRoom;
        HouseBlockNode previewNode;

        Sprite Sample(string id)
        {
            if(!_owner.sampleSprites.TryGetValue(id,out var sprite))
                _owner.sampleSprites[id]=sprite=Resources.Load<Sprite>("PearlTide/HouseFinishSamples/"+id);
            return sprite;
        }

        bool InlineDeck => _owner.activeTab==HouseEditorUI.ActionTab.Edit && _owner.PlatformSelected;
        bool Picking => InlineDeck || _owner.activeTab==HouseEditorUI.ActionTab.Materials;

        internal void BindMaterialPicker()
        {
            _owner.palette=_owner.replacementPanel.GetComponent<HouseMaterialPalette>();
            IslandBuildingEditor.Caption(_owner.palette.materialEntry,GameText.Get("HouseEditorUI.Materials.BindMaterialPicker"));
            var brush=BuildActionIcon.Stamp(_owner.palette.materialEntry.transform,GameText.Get("HouseEditorUI.Materials.BindMaterialPicker.2"),Vector2.one*.5f,Vector2.zero,47);
            brush.sprite=Sample("brush");
            _owner.palette.materialEntry.gameObject.AddComponent<IconButtonCaption>().Bind(brush,_owner.palette.materialEntry.GetComponentInChildren<Text>(true));
            _owner.palette.materialEntry.onClick.AddListener(ToggleMaterialPage);
            _owner.palette.materialBack.gameObject.SetActive(false);
            _owner.palette.materialSearch.gameObject.SetActive(false);
            _owner.palette.noMaterials.gameObject.SetActive(false);
            var go=new GameObject("调色轮",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseColorPicker));
            go.transform.SetParent(_owner.palette.materialPage,false);
            colorPicker=go.GetComponent<HouseColorPicker>();
            valueLabel=HouseEditorUI.Instantiate(_owner.palette.materialHeading,_owner.palette.materialPage,false);
            valueLabel.text=GameText.Get("HouseEditorUI.Materials.BindMaterialPicker.3");
            valueLabel.fontSize=15;
            valueLabel.raycastTarget=false;
            _owner.palette.materialHeading.fontSize=16;
            _owner.palette.materialHeading.raycastTarget=false;
            for(int i=0;i<HouseEditorUI.Pigments.Length+2;i++)
            {
                int index=i;
                string name=i==0 ? GameText.Get("HouseEditorUI.Materials.BindMaterialPicker.4") : i==HouseEditorUI.Pigments.Length+1 ? GameText.Get("HouseEditorUI.Materials.BindMaterialPicker.5") : GameText.Get(HouseEditorUI.Pigments[i-1].key);
                var button=CreateSampleButton(_owner.palette.materialPage,name,true);
                button.onClick.AddListener(()=>ChoosePaint(index));
                _owner.paints.Add(button);
            }
            _owner.palette.materialPage.gameObject.SetActive(false);
        }

        Button CreateSampleButton(Transform parent,string name,bool pigment)
        {
            var button=IslandBuildingEditor.PaperButton(_owner.palette.materialCardTemplate,parent,name,null);
            button.transition=Selectable.Transition.ColorTint;
            button.image.sprite=Sample(pigment ? "pigment" : "card");
            button.image.type=pigment ? Image.Type.Simple : Image.Type.Sliced;
            var card=button.GetComponent<HouseMaterialCard>();
            var face=card.face;
            face.sprite=button.image.sprite;
            face.type=button.image.type;
            face.raycastTarget=false;
            var r=face.rectTransform;
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=Vector2.one*.5f;
            r.offsetMin=Vector2.one*2;r.offsetMax=-Vector2.one*2;
            card.SetSample(Sample("pigment"), Vector2.one * (pigment ? 26 : 68));
            return button;
        }

        void ChoosePaint(int index)
        {
            if(index==_owner.paints.Count-1)
            {
                _owner.wheelOpen=!_owner.wheelOpen;
                if(_owner.ScopeOpen)_owner.ScopeFinishesFeature.RefreshScopePicker();else _owner.RefreshBuildingMode();
                return;
            }
            ApplyColor(index==0 ? (Color?)null : (Color)HouseEditorUI.Pigments[index-1].color);
        }

        void ApplyColor(Color? color)
        {
            if(_owner.ScopeOpen)
            {
                string tint=color.HasValue?ColorUtility.ToHtmlStringRGB(color.Value):"";
                _owner.ScopeFinishesFeature.ApplyScope(new Dictionary<string,string>{{"color."+_owner.slotId,tint}});return;
            }
            if(!Picking || _owner.slotId==null || _owner.selectedStructureId!=_owner.materialBlock)return;
            string hex=color.HasValue ? ColorUtility.ToHtmlStringRGB(color.Value) : null;
            var node=_owner.owner.Session.Document.Find(_owner.materialBlock);
            if(node is ItemNode platform && platform.Get<PlatformPart>() is PlatformPart deck)
            {
                if(deck.tint==hex)return;
                _owner.owner.Session.Execute("平台配色",doc=>((ItemNode)doc.Require(platform.id)).RequirePart<PlatformPart>().tint=hex);
                _owner.RefreshBuildingMode();
                return;
            }
            if(node is not HouseBlockNode block)return;
            if(block.surfaceColors.GetValueOrDefault(_owner.slotId)==hex)return;
            string id=block.id,slot=_owner.slotId;
            _owner.owner.Session.Execute(GameText.Get("HouseEditorUI.Materials.ApplyColor"),doc=>
            {
                var target=(HouseBlockNode)doc.Require(id);
                if(hex==null)target.surfaceColors.Remove(slot);
                else target.surfaceColors[slot]=hex;
            });
            _owner.RefreshBuildingMode();
        }

        internal void PreviewColor(Color? color)
        {
            if(_owner.ScopeOpen)return;
            if(_owner.materialBlock!=null && _owner.owner && _owner.owner.Session!=null &&
                _owner.owner.Session.Document.Find(_owner.materialBlock) is ItemNode platform && platform.Has<PlatformPart>() &&
                _owner.owner.TryGetNodeObject(platform.id,out var deckRoot) && deckRoot.GetComponentInChildren<DeckFinishView>(true) is DeckFinishView view)
            {
                var preview=color.HasValue?(ItemNode)platform.Copy():platform;
                if(color.HasValue)preview.RequirePart<PlatformPart>().tint=ColorUtility.ToHtmlStringRGB(color.Value);
                view.ApplyItem(preview);
                return;
            }
            if(!color.HasValue)
            {
                if(previewRoom && _owner.owner && _owner.owner.Session!=null && _owner.owner.Session.Document.Find(previewNode.id) is HouseBlockNode saved)
                    previewRoom.SyncFinishes(saved);
                previewRoom=null;previewNode=null;
                return;
            }
            if(!previewRoom)
            {
                if(_owner.owner.Session.Document.Find(_owner.materialBlock) is not HouseBlockNode block ||
                    !_owner.owner.TryGetNodeObject(block.id,out var root))return;
                previewRoom=root.GetComponentInChildren<HouseBlockView>();
                if(!previewRoom)return;
                previewNode=(HouseBlockNode)block.Copy();
            }
            previewNode.surfaceColors[_owner.slotId]=ColorUtility.ToHtmlStringRGB(color.Value);
            previewRoom.SyncFinishes(previewNode);
        }

        void SetMaterialSlot(string id)
        {
            PreviewColor(null);
            _owner.slotId=id;_owner.wheelOpen=false;
            _owner.palette.materialScroll.StopMovement();
            _owner.palette.materialScroll.content.anchoredPosition=Vector2.zero;
            if(_owner.ScopeOpen)_owner.ScopeFinishesFeature.RefreshScopePicker();else _owner.RefreshBuildingMode();
        }
        void ToggleMaterialPage()
        {
            if(_owner.activeTab==HouseEditorUI.ActionTab.Materials)
            {
                PreviewColor(null);
                _owner.activeTab=previousMaterialTab;_owner.wheelOpen=false;
            }
            else
            {
                previousMaterialTab=_owner.activeTab;_owner.activeTab=HouseEditorUI.ActionTab.Materials;
            }
            _owner.RefreshBuildingMode();
        }
        internal void BackFromMaterials()
        {
            if(_owner.wheelOpen){_owner.wheelOpen=false;_owner.RefreshBuildingMode();}
            else ToggleMaterialPage();
        }

        internal int PresentMaterialPicker(HouseBlockDefinition definition,BuildingNode block,bool visible)
        {
            _owner.slots=visible && definition ? definition.MaterialSlots().Where(s=>s.Choices.Any()).ToArray() : Array.Empty<HouseMaterialSlot>();
            if(visible && block is ItemNode item && item.Has<PlatformPart>() &&
                _owner.owner.FindDefinition(item.itemId) is BuildingItemDefinition asset && asset.prefab &&
                asset.prefab.GetComponentInChildren<DeckFinishView>(true) is DeckFinishView deck && deck.finishes)
            {
                var slot=deck.finishes.Slot("deck","平台表面","deck-original");
                var original=new RoofMaterialOption
                {
                    id=slot.defaultId,displayNameKey="finish.deck-original",
                    material=deck.GetComponentInChildren<RuntimeCutSurface>(true).GetComponent<Renderer>().sharedMaterial
                };
                slot.options=slot.Choices.Where(o=>o.material && (o.id is "wood" or "plaster" or "limestone" or "travertine" or "pool-tile")).Prepend(original).ToArray();
                _owner.slots=new[]{slot};
            }
            bool platform=block is ItemNode deckNode && deckNode.Has<PlatformPart>();
            bool inline=visible && platform && InlineDeck;
            bool available=_owner.slots.Length>0,open=available && Picking;
            bool entry=available && !platform;
            _owner.palette.materialEntry.gameObject.SetActive(entry);
            _owner.palette.materialPage.gameObject.SetActive(open);
            int width=entry ? 112 : 165;
            IslandBuildingEditor.TopLeft(_owner.adjustTab,20,64,_owner.replaceTab.gameObject.activeSelf?width:350,42);
            IslandBuildingEditor.TopLeft(_owner.replaceTab,entry ? 139 : 195,64,width,42);
            if(!available)return 170;
            IslandBuildingEditor.TopLeft(_owner.palette.materialEntry,258,64,112,42);
            _owner.palette.materialEntry.image.color=open ? _owner.selectedFill : _owner.idleFill;
            if(!open)return 170;
            if(_owner.materialBlock!=block.id || !_owner.slots.Any(s=>s.id==_owner.slotId))
            {
                PreviewColor(null);
                _owner.materialBlock=block.id;
                if(!_owner.slots.Any(s=>s.id==_owner.slotId))SetMaterialSlot(_owner.slots[0].id);
            }
            int height=DrawMaterialChoices(block);
            int top=inline ? (_owner.measurementsOpen?286:118) : 118;
            IslandBuildingEditor.TopLeft(_owner.palette.materialPage,20,top,350,height);
            return top+14+height;
        }

        internal int DrawMaterialChoices(BuildingNode block)
        {
            var slot=_owner.slots.First(s=>s.id==_owner.slotId);
            var room=block as HouseBlockNode;
            var platform=(block as ItemNode)?.Get<PlatformPart>();
            var finish=slot.Resolve(platform!=null?platform.finish:room.MaterialId(slot.id));
            PresentSurfaceTabs(slot);
            var choices=slot.Choices.Where(option=>option.id=="deck-original" || _owner.owner.AllowsFinish(option.id)).ToArray();
            int rows=(choices.Length+2)/3,visibleRows=Math.Min(3,rows);
            for(int i=0;i<choices.Length;i++)PresentSample(i,slot,choices[i],finish,block.id);
            for(int i=choices.Length;i<_owner.materialCards.Count;i++)_owner.materialCards[i].gameObject.SetActive(false);
            int height=visibleRows*62;
            var scroll=_owner.palette.materialScroll;
            float offset=scroll.content.anchoredPosition.y;
            IslandBuildingEditor.TopLeft(scroll,0,46,338,height);
            IslandBuildingEditor.TopLeft(scroll.content,0,0,338,rows*62);
            scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,rows*62-height));
            scroll.vertical=rows>visibleRows;
            scroll.verticalScrollbar.gameObject.SetActive(scroll.vertical);
            IslandBuildingEditor.TopLeft(scroll.verticalScrollbar,340,46,8,height);
            int bottom=48+height;
            _owner.palette.materialHeading.text=HouseEditorUI.ChoiceName(finish);
            IslandBuildingEditor.TopLeft(_owner.palette.materialHeading,2,bottom,330,24);
            bottom+=27;
            var color=room!=null?finish.ColorFor(room,slot.id):
                ColorUtility.TryParseHtmlString("#"+platform.tint,out var tint)?tint:finish.DefaultColor;
            bool natural=room!=null?!room.surfaceColors.ContainsKey(slot.id):string.IsNullOrEmpty(platform.tint);
            PresentPaints(natural,finish,color,bottom);
            bottom+=42;
            colorPicker.gameObject.SetActive(_owner.wheelOpen);
            valueLabel.gameObject.SetActive(_owner.wheelOpen);
            if(_owner.wheelOpen)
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
            float step=350f/_owner.slots.Length;
            for(int i=0;i<_owner.slots.Length;i++)
            {
                var slot=_owner.slots[i];
                if(i==_owner.surfaceTabs.Count)
                    _owner.surfaceTabs.Add(IslandBuildingEditor.PaperButton(_owner.palette.materialBack,_owner.palette.materialPage,GameText.Get("HouseEditorUI.Materials.PresentSurfaceTabs"),null));
                var tab=_owner.surfaceTabs[i];
                tab.gameObject.SetActive(true);
                string label=_owner.ScopeOpen ? slot.displayName : slot.id==HouseBlockNode.RoofSlot ? (slot.scopeLabel ?? GameText.Get("HouseEditorUI.Materials.PresentSurfaceTabs.3")) : HouseEditorUI.SlotName(slot);
                IslandBuildingEditor.Caption(tab,label);
                tab.image.sprite=Sample("card");tab.image.type=Image.Type.Sliced;
                tab.image.color=slot==current ? HouseEditorUI.SeaInk : HouseEditorUI.PaperFace;
                var text=tab.GetComponentInChildren<Text>(true);
                text.color=slot==current ? Color.white : _owner.ink;
                text.fontSize=Mathf.Clamp(Mathf.FloorToInt((step-9)/Mathf.Max(1,label.Length)),12,17);
                IslandBuildingEditor.TopLeft(tab,i*step,0,step-5,34);
                tab.onClick.RemoveAllListeners();tab.onClick.AddListener(()=>SetMaterialSlot(slot.id));
            }
            for(int i=_owner.slots.Length;i<_owner.surfaceTabs.Count;i++)_owner.surfaceTabs[i].gameObject.SetActive(false);
        }

        void PresentSample(int i,HouseMaterialSlot slot,RoofMaterialOption choice,RoofMaterialOption current,string blockId)
        {
            if(i==_owner.materialCards.Count)_owner.materialCards.Add(CreateSampleButton(_owner.palette.materialScroll.content,GameText.Get("HouseEditorUI.Materials.PresentSample"),false));
            var button=_owner.materialCards[i];
            button.gameObject.SetActive(true);
            button.name=HouseEditorUI.ChoiceName(choice);
            IslandBuildingEditor.Caption(button,button.name);
            IslandBuildingEditor.TopLeft(button,i%3*113,i/3*62,108,57);
            bool selected=choice.id==current.id;
            button.image.color=selected ? HouseEditorUI.SeaInk : HouseEditorUI.Rim;
            var card=button.GetComponent<HouseMaterialCard>();
            card.face.color=selected ? HouseEditorUI.SelectedFace : HouseEditorUI.PaperFace;
            var wall=slot.id==HouseBlockNode.WallSlot || slot.id==HouseBlockNode.InteriorWallSlot;
            string icon=choice.id switch {"deck-original"=>"wood","canvas"=>"plaster","trellis"=>"wood","palm-vault"=>"thatch","teak-vault"=>"wood","ash-vault"=>"honey-timber",_=>choice.id};
            card.SetSample((wall ? Sample("wall-"+choice.id) : null) ?? Sample(icon),new Vector2(84,57));
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(()=>
            {
                BuildingGeometry.FinishPreviewCache.Click(slot.id,choice.id);
                warmBlock=null;warmVersion++;
                if(_owner.ScopeOpen)
                {
                    _owner.ScopeFinishesFeature.ApplyScope(new Dictionary<string,string>{{slot.id,choice.id}});return;
                }
                if(selected || !Picking || _owner.selectedStructureId!=blockId || _owner.slotId!=slot.id)return;
                _owner.owner.Session.Execute(GameText.Get("HouseEditorUI.Materials.PresentSample.2")+HouseEditorUI.SlotName(slot)+GameText.Get("ui.finish"),doc=>
                {
                    var node=doc.Require(blockId);
                    if(node is ItemNode item)item.RequirePart<PlatformPart>().finish=choice.id==slot.defaultId?null:choice.id;
                    else ((HouseBlockNode)node).SetMaterial(slot.id,choice.id);
                });
                _owner.RefreshBuildingMode();
            });
        }

        void PresentPaints(bool natural,RoofMaterialOption finish,Color current,int top)
        {
            
            for(int i=0;i<_owner.paints.Count;i++)
            {
                var button=_owner.paints[i];
                bool wheel=i==_owner.paints.Count-1,original=i==0;
                Color pigment=wheel ? Color.white : original ? finish.DefaultColor : (Color)HouseEditorUI.Pigments[i-1].color;
                bool selected=wheel ? _owner.wheelOpen : original ? natural : !natural && ((Color32)current).Equals((Color32)pigment);
                button.image.color=selected ? HouseEditorUI.SeaInk : HouseEditorUI.Rim;
                var card=button.GetComponent<HouseMaterialCard>();
                card.face.color=wheel ? HouseEditorUI.PaperFace : pigment;
                card.sample.color=wheel || original ? Color.white : pigment;
                card.SetSample(wheel ? Sample("wheel") : original ? BuildActionIcon.SpriteFor(BuildActionIcon.Action.Undo) : Sample("pigment"),
                    Vector2.one*(wheel ? 42 : original ? 18 : 21));
                IslandBuildingEditor.TopLeft(button,2+i*38,top,32,32);
            }
        }
    }
}
