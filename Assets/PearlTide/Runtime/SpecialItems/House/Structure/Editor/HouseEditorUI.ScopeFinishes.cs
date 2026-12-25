using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class HouseEditorUI
    {
        Button houseBrush,floorBrush;
        RectTransform scopeCard;
        Transform pickerHome;
        RectTransform houseDetails;
        float closedCardHeight;
        string scopeId;
        HouseBlockNode scopeDraft;
        HouseMaterialSlot[] scopeSlots;
        int scopeRevision;
        internal bool ScopeOpen=>scopeDraft!=null;
        internal bool HouseFinishesOpen=>ScopeOpen && scopeCard==houseTools.transform;
        IslandOrbitCamera ceilingCamera;
        void EndCeilingView()
        {
            if(ceilingCamera)ceilingCamera.EndCeiling();
            ceilingCamera=null;
        }

        void BindScopeFinishes()
        {
            pickerHome=palette.materialPage.parent;
            houseDetails=enterBuildingMode.transform.parent.Find("Precise transforms") as RectTransform;
            Button Brush(Transform parent,float x,float y,float width)
            {
                var button=Instantiate(palette.materialEntry,parent,false);
                button.onClick=new Button.ButtonClickedEvent();
                button.onClick.AddListener(ToggleScope);
                button.gameObject.SetActive(true);
                IslandBuildingEditor.TopLeft(button,x,y,width,34);
                return button;
            }
            IslandBuildingEditor.TopLeft(enterBuildingMode,14,59,72,34);
            houseBrush=Brush(enterBuildingMode.transform.parent,91,59,55);
            IslandBuildingEditor.TopLeft(furnishFloor,10,8,124,34);
            IslandBuildingEditor.TopLeft(floorHierarchy,139,8,124,34);
            floorBrush=Brush(floorActions.transform,268,8,122);
        }

        void RefreshScopeEntry()
        {
            if(!houseBrush)return;
            if(ScopeOpen && (BuildingMode || owner.SelectedId!=scopeId || !scopeCard.gameObject.activeInHierarchy ||
                scopeCard==houseBrush.transform.parent && houseDetails && houseDetails.gameObject.activeSelf))
                CloseScope();
            if(ScopeOpen && scopeRevision!=owner.Session.Revision)RefreshScopePicker();
            var floor=owner.Session?.Document.Find(owner.SelectedId) as HouseFloorNode;
            floorBrush.gameObject.SetActive(floor!=null && floor.index>=0);
        }

        internal void CloseScope()
        {
            EndCeilingView();
            if(!ScopeOpen)return;
            scopeDraft=null;scopeId=null;
            palette.materialPage.gameObject.SetActive(false);
            palette.materialPage.SetParent(pickerHome,false);
            if(scopeCard==houseTools.transform)
            {
                palette.materialPage.localScale=Vector3.one;
                dockPage=null;
                houseTools.SetActive(false);
            }
            else
            {
                float detailsHeight=scopeCard==houseBrush.transform.parent && houseDetails && houseDetails.gameObject.activeSelf ? houseDetails.rect.height : 0;
                scopeCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,closedCardHeight+detailsHeight);
            }
            scopeCard=null;wheelOpen=false;materialBlock=null;
            houseBrush.image.color=floorBrush.image.color=idleFill;
        }

        internal void ToggleHouseFinishes()
        {
            if(BuildingMode || owner.Session.Document.Find(owner.SelectedId) is not HouseNode)return;
            if(HouseFinishesOpen){CloseScope();return;}
            CloseScope();
            houseTools.SetActive(true);
            dockPage=palette.materialPage.gameObject;
            OpenScope((RectTransform)houseTools.transform);
        }

        void ToggleScope()
        {
            if(ScopeOpen){CloseScope();return;}
            var node=owner.Session.Document.Find(owner.SelectedId);
            if(node is not HouseNode && node is not HouseFloorNode {index:>=0})return;
            var floor=node as HouseFloorNode;
            if(floor==null && houseDetails && houseDetails.gameObject.activeSelf)
                houseBrush.transform.parent.Find("Exact values").GetComponent<Button>().onClick.Invoke();
            OpenScope((RectTransform)(floor==null?houseBrush.transform.parent:floorBrush.transform.parent));
        }

        void OpenScope(RectTransform card)
        {
            var node=owner.Session.Document.Require(owner.SelectedId);
            scopeCard=card;
            closedCardHeight=scopeCard.rect.height;
            scopeId=node.id;scopeDraft=new HouseBlockNode{id=node.id};
            slotId=null;wheelOpen=false;
            palette.materialScroll.StopMovement();
            palette.materialScroll.content.anchoredPosition=Vector2.zero;
            palette.materialPage.SetParent(scopeCard,false);
            palette.materialPage.gameObject.SetActive(true);
            (node is HouseNode?houseBrush:floorBrush).image.color=selectedFill;
            RefreshScopePicker();
        }

        void RefreshScopePicker()
        {
            var node=owner.Session.Document.Require(scopeId);
            var floor=node as HouseFloorNode;
            var blocks=owner.Session.Document.Children(floor?.parentId??scopeId).OfType<HouseBlockNode>()
                .ToArray();
            var defaults=floor==null?((HouseNode)node).finishDefaults:floor.finishDefaults;
            var surfaces=new List<(HouseBlockNode block,HouseMaterialSlot slot,string key)>();
            foreach(var block in blocks)
            {
                if(owner.FindDefinition(block.definitionId) is not HouseBlockDefinition definition)continue;
                if(floor!=null && (floor.index<block.floorIndex ||
                    floor.index>=block.floorIndex+Mathf.Max(1,definition.frameSections.Length)))continue;
                foreach(var source in definition.MaterialSlots())
                    if(source.interior==(floor!=null) && source.Choices.Any())
                        surfaces.Add((block,source,definition.FinishDefaultKey(source.id)));
            }
            scopeDraft.surfaceColors.Clear();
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
                scopeDraft.SetMaterial(key,slot.Resolve(choice).id);
                string color=defaults.GetValueOrDefault("color."+key) ??
                    (upperFrameStorey ? null : first.block.surfaceColors.GetValueOrDefault(first.slot.id));
                if(!string.IsNullOrEmpty(color))scopeDraft.surfaceColors[key]=color;
            }
            scopeSlots=available.ToArray();
            if(scopeSlots.Length==0){CloseScope();return;}
            if(!scopeSlots.Any(slot=>slot.id==slotId)){slotId=scopeSlots[0].id;wheelOpen=false;}
            scopeRevision=owner.Session.Revision;
            slots=scopeSlots;
            int height=DrawMaterialChoices(scopeDraft);
            if(floor!=null && slotId==HouseBlockNode.CeilingSlot)
            {
                if(!ceilingCamera && owner.sceneCamera && owner.sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit)
                    && owner.TryGetNodeObject(floor.parentId,out var root)
                    && root.GetComponentInChildren<HouseRoomConnectivity>(true) is HouseRoomConnectivity house
                    && orbit.BeginCeiling(house,floor.index))ceilingCamera=orbit;
                palette.materialHeading.text+=ceilingCamera?GameText.Get("HouseEditorUI.ScopeFinishes.RefreshScopePicker"):GameText.Get("HouseEditorUI.ScopeFinishes.RefreshScopePicker.2");
            }
            else EndCeilingView();
            if(HouseFinishesOpen)
            {
                IslandBuildingEditor.TopLeft(palette.materialPage,20,8,350,height);
                LayoutHouseDock();
                return;
            }
            IslandBuildingEditor.TopLeft(palette.materialPage,25,closedCardHeight,350,height);
            scopeCard.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,closedCardHeight+height+9);
        }

        void ApplyScope(Dictionary<string,string> changes)
        {
            if(!ScopeOpen || owner.SelectedId!=scopeId)return;
            owner.Session.Execute(GameText.Get("HouseEditorUI.ScopeFinishes.ApplyScope"),doc=>{
                var node=doc.Require(scopeId);var floor=node as HouseFloorNode;
                var defaults=floor!=null?floor.finishDefaults:((HouseNode)node).finishDefaults;
                foreach(var pair in changes)defaults[pair.Key]=pair.Value;
                foreach(var block in doc.Children(floor?.parentId??scopeId).OfType<HouseBlockNode>())
                    if((floor==null||block.floorIndex==floor.index) && owner.FindDefinition(block.definitionId) is HouseBlockDefinition def)
                        def.ApplyFinishDefaults(block,changes);
            });
            if(ScopeOpen)RefreshScopePicker();
        }
    }
}
