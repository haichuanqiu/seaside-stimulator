using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class RoomScopeFinishesController
    {
        readonly HouseEditorUI _owner;
        internal RoomScopeFinishesController(HouseEditorUI _owner) => this._owner = _owner;

        HouseMaterialSlot[] scopeSlots;
        int scopeRevision;
        IslandOrbitCamera ceilingCamera;
        internal void EndCeilingView()
        {
            if(ceilingCamera)ceilingCamera.EndCeiling();
            ceilingCamera=null;
        }

        internal void BindScopeFinishes()
        {
            _owner.pickerHome=_owner.palette.materialPage.parent;
            _owner.houseDetails=_owner.enterBuildingMode.transform.parent.Find("Precise transforms") as RectTransform;
            Button Brush(Transform parent,float x,float y,float width)
            {
                var button=HouseEditorUI.Instantiate(_owner.palette.materialEntry,parent,false);
                button.onClick=new Button.ButtonClickedEvent();
                button.onClick.AddListener(ToggleScope);
                button.gameObject.SetActive(true);
                IslandBuildingEditor.TopLeft(button,x,y,width,34);
                return button;
            }
            IslandBuildingEditor.TopLeft(_owner.enterBuildingMode,14,59,72,34);
            _owner.houseBrush=Brush(_owner.enterBuildingMode.transform.parent,91,59,55);
            IslandBuildingEditor.TopLeft(_owner.furnishFloor,10,8,124,34);
            IslandBuildingEditor.TopLeft(_owner.floorHierarchy,139,8,124,34);
            _owner.floorBrush=Brush(_owner.floorActions.transform,268,8,122);
        }

        internal void RefreshScopeEntry()
        {
            if(!_owner.houseBrush)return;
            if(_owner.ScopeOpen && (_owner.BuildingMode || _owner.owner.SelectedId!=_owner.scopeId || !_owner.scopeCard.gameObject.activeInHierarchy ||
                _owner.scopeCard==_owner.houseBrush.transform.parent && _owner.houseDetails && _owner.houseDetails.gameObject.activeSelf))
                _owner.CloseScope();
            if(_owner.ScopeOpen && scopeRevision!=_owner.owner.Session.Revision)RefreshScopePicker();
            var floor=_owner.owner.Session?.Document.Find(_owner.owner.SelectedId) as HouseFloorNode;
            _owner.floorBrush.gameObject.SetActive(floor!=null && floor.index>=0);
        }

        void ToggleScope()
        {
            if(_owner.ScopeOpen){_owner.CloseScope();return;}
            var node=_owner.owner.Session.Document.Find(_owner.owner.SelectedId);
            if(node is not HouseNode && node is not HouseFloorNode {index:>=0})return;
            var floor=node as HouseFloorNode;
            if(floor==null && _owner.houseDetails && _owner.houseDetails.gameObject.activeSelf)
                _owner.houseBrush.transform.parent.Find("Exact values").GetComponent<Button>().onClick.Invoke();
            OpenScope((RectTransform)(floor==null?_owner.houseBrush.transform.parent:_owner.floorBrush.transform.parent));
        }

        internal void OpenScope(RectTransform card)
        {
            var node=_owner.owner.Session.Document.Require(_owner.owner.SelectedId);
            _owner.scopeCard=card;
            _owner.closedCardHeight=_owner.scopeCard.rect.height;
            _owner.scopeId=node.id;_owner.scopeDraft=new HouseBlockNode{id=node.id};
            _owner.slotId=null;_owner.wheelOpen=false;
            _owner.palette.materialScroll.StopMovement();
            _owner.palette.materialScroll.content.anchoredPosition=Vector2.zero;
            _owner.palette.materialPage.SetParent(_owner.scopeCard,false);
            _owner.palette.materialPage.gameObject.SetActive(true);
            (node is HouseNode?_owner.houseBrush:_owner.floorBrush).image.color=_owner.selectedFill;
            RefreshScopePicker();
        }

        internal void RefreshScopePicker()
        {
            var node=_owner.owner.Session.Document.Require(_owner.scopeId);
            var floor=node as HouseFloorNode;
            var blocks=_owner.owner.Session.Document.Children(floor?.parentId??_owner.scopeId).OfType<HouseBlockNode>()
                .ToArray();
            var defaults=floor==null?((HouseNode)node).finishDefaults:floor.finishDefaults;
            var surfaces=new List<(HouseBlockNode block,HouseMaterialSlot slot,string key)>();
            foreach(var block in blocks)
            {
                if(_owner.owner.FindDefinition(block.definitionId) is not HouseBlockDefinition definition)continue;
                if(floor!=null && (floor.index<block.floorIndex ||
                    floor.index>=block.floorIndex+Mathf.Max(1,definition.frameSections.Length)))continue;
                foreach(var source in definition.MaterialSlots())
                    if(source.interior==(floor!=null) && source.Choices.Any())
                        surfaces.Add((block,source,definition.FinishDefaultKey(source.id)));
            }
            _owner.scopeDraft.surfaceColors.Clear();
            var available=new List<HouseMaterialSlot>();
            foreach(var group in surfaces.GroupBy(entry=>entry.key))
            {
                var first=group.First();
                string key=group.Key;
                var slot=new HouseMaterialSlot{
                    id=key,displayName=string.IsNullOrEmpty(first.slot.scopeLabel)?first.slot.displayName:first.slot.scopeLabel,
                    defaultId=first.slot.defaultId,
                    options=group.SelectMany(entry=>entry.slot.Choices).GroupBy(o=>o.id).Select(g=>g.First()).ToArray()
                };
                available.Add(slot);
                bool upperFrameStorey=floor!=null && first.block.floorIndex!=floor.index;
                string choice=defaults.GetValueOrDefault(key) ?? (upperFrameStorey ? null : first.block.MaterialId(first.slot.id));
                _owner.scopeDraft.SetMaterial(key,slot.Resolve(choice).id);
                string color=defaults.GetValueOrDefault("color."+key) ??
                    (upperFrameStorey ? null : first.block.surfaceColors.GetValueOrDefault(first.slot.id));
                if(!string.IsNullOrEmpty(color))_owner.scopeDraft.surfaceColors[key]=color;
            }
            scopeSlots=available.ToArray();
            if(scopeSlots.Length==0){_owner.CloseScope();return;}
            if(!scopeSlots.Any(slot=>slot.id==_owner.slotId)){_owner.slotId=scopeSlots[0].id;_owner.wheelOpen=false;}
            scopeRevision=_owner.owner.Session.Revision;
            _owner.slots=scopeSlots;
            int height=_owner.MaterialsFeature.DrawMaterialChoices(_owner.scopeDraft);
            if(floor!=null && _owner.slotId==HouseBlockNode.CeilingSlot)
            {
                if(!ceilingCamera && _owner.owner.sceneCamera && _owner.owner.sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit)
                    && _owner.owner.TryGetNodeObject(floor.parentId,out var root)
                    && root.GetComponentInChildren<HouseRoomConnectivity>(true) is HouseRoomConnectivity house
                    && orbit.BeginCeiling(house,floor.index))ceilingCamera=orbit;
            }
            else EndCeilingView();
            if(_owner.HouseFinishesOpen)
            {
                IslandBuildingEditor.TopLeft(_owner.palette.materialPage,20,8,350,height);
                _owner.DockFeature.LayoutHouseDock();
                return;
            }
            IslandBuildingEditor.TopLeft(_owner.palette.materialPage,25,_owner.closedCardHeight,350,height);
            _owner.scopeCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,_owner.closedCardHeight+height+9);
        }

        internal void ApplyScope(Dictionary<string,string> changes)
        {
            if(!_owner.ScopeOpen || _owner.owner.SelectedId!=_owner.scopeId)return;
            _owner.owner.Session.Execute(GameText.Get("HouseEditorUI.ScopeFinishes.ApplyScope"),doc=>{
                var node=doc.Require(_owner.scopeId);var floor=node as HouseFloorNode;
                var defaults=floor!=null?floor.finishDefaults:((HouseNode)node).finishDefaults;
                foreach(var pair in changes)defaults[pair.Key]=pair.Value;
                foreach(var block in doc.Children(floor?.parentId??_owner.scopeId).OfType<HouseBlockNode>())
                    if((floor==null||block.floorIndex==floor.index) && _owner.owner.FindDefinition(block.definitionId) is HouseBlockDefinition def)
                        def.ApplyFinishDefaults(block,changes);
            });
            if(_owner.ScopeOpen)RefreshScopePicker();
        }
    }
}
