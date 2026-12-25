using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class HouseEditorUI
    {
        string outlineHost;
        OutlineEditTool outlineTool;
        HouseOutlineTool roomOutlineTool;
        bool CanDeleteOutline => roomOutlineTool?.CanDelete ?? (outlineTool?.CanDeleteSelection==true);
        void DeleteOutlineSelection() { if(roomOutlineTool!=null)roomOutlineTool.DeleteSelected();else outlineTool?.DeleteSelected(); }
        RuntimeCutSurface outlineDeck;
        RectTransform outlinePresets;
        Button[] presetButtons;
        int presetState;
        HouseOutlineTool presetOwner;

        void BindOutlinePresets()
        {
            outlinePresets=new GameObject("房屋轮廓预设",typeof(RectTransform)).GetComponent<RectTransform>();
            outlinePresets.SetParent(replacementPanel.transform,false);
            IslandBuildingEditor.TopLeft(outlinePresets,20,110,350,56);
            var shapes=HouseOutlinePreset.Shapes;
            presetButtons=new Button[shapes.Length];
            for(int i=0;i<shapes.Length;i++)
            {
                var shape=shapes[i];
                var button=IslandBuildingEditor.PaperButton(adjustTab,outlinePresets,shape.Name,()=>roomOutlineTool?.ApplyPreset(shape));
                presetButtons[i]=button;
                IslandBuildingEditor.TopLeft(button,i*59,0,54,54);
                var label=button.GetComponentInChildren<Text>(true);
                IslandBuildingEditor.TopLeft(label,1,31,52,21);
                label.fontSize=14;
                label.resizeTextForBestFit=false;
                var icon=new GameObject("轮廓",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseOutlinePresetIcon))
                    .GetComponent<HouseOutlinePresetIcon>();
                icon.transform.SetParent(button.transform,false);
                IslandBuildingEditor.TopLeft(icon,13,7,28,21);
                icon.Shape=shape;
                icon.raycastTarget=false;
            }
            outlinePresets.gameObject.SetActive(false);
        }

        void ShowOutlinePresets(bool visible)
        {
            outlinePresets.gameObject.SetActive(visible);
            if(!visible || (presetOwner==roomOutlineTool && presetState==owner.Session.StateId))return;
            presetOwner=roomOutlineTool;
            presetState=owner.Session.StateId;
            var block=(HouseBlockNode)owner.Session.Document.Require(outlineHost);
            var points=block.footprint ?? HouseFootprint.Rectangle;
            for(int i=0;i<presetButtons.Length;i++)
            {
                var button=presetButtons[i];
                var icon=button.GetComponentInChildren<HouseOutlinePresetIcon>(true);
                bool active=icon.Shape.Matches(points,icon.Shape.Fit(points));
                button.image.color=active ? ink : new Color32(235,226,204,255);
                icon.color=active ? paper : ink;
                button.GetComponentInChildren<Text>(true).color=icon.color;
            }
        }

        internal bool EditingCurve=>outlineHost!=null;
        internal bool CanEditCurve
        {
            get
            {
                if(!BuildingMode || entrySteps!=null || treeOpen || activeTab==ActionTab.Add || selectedStructureId==null)return false;
                var node=owner.Session.Document.Find(selectedStructureId);
                if(node is HouseBlockNode block)return Definition(block) is HouseBlockDefinition { IsFrame:false };
                return IsHousePlatform(node) && node.HasPart<OutlinePart>();
            }
        }

        internal void ShowCurveDetails()
        {
            if(PlatformSelected)platformDetails=true;
            StepBack();
        }

        internal void ToggleCurvePage()
        {
            if(!CanEditCurve || HasActivePreview)return;
            CloseSceneMenu();
            PreviewColor(null);
            eaveMode=false;
            activeTab=ActionTab.Edit;
            ToggleOutline();
        }

        void ToggleOutline()
        {
            if(outlineHost!=null) StopOutline();
            else if(owner.TryGetNodeObject(selectedStructureId,out var root))
            {
                if(owner.Session.Document.Find(selectedStructureId) is HouseBlockNode block)
                {
                    var room=root.GetComponentInChildren<HouseBlockView>();
                    if(!room)return;
                    measurementsOpen=treeOpen=false;
                    outlineHost=block.id;
                    roomOutlineTool=new HouseOutlineTool(owner,outlineHost,edited=>
                    {
                        fixtureCache.Restore(owner,edited.id,true);
                        houseHandler.RefreshFloorCuts(houseId,edited.floorIndex);
                    });
                    owner.status.text=GameText.Get("HouseEditorUI.PlatformOutline.ToggleOutline");
                    RefreshBuildingMode();
                    return;
                }
                outlineDeck=root.GetComponentInChildren<RuntimeCutSurface>();
                if (!outlineDeck) return;
                measurementsOpen = treeOpen = false;
                outlineHost=selectedStructureId;
                outlineTool=new OutlineEditTool(owner,outlineHost,outlineDeck.transform,PreviewOutline,(item,result)=>
                    owner.Session.Execute(GameText.Get("HouseEditorUI.PlatformOutline.ToggleOutline.2"),doc=>{
                        var platform=(ItemNode)doc.Require(item.id);
                        platform.RequirePart<OutlinePart>().shape =result;
                    }));
                owner.status.text=OutlineEditTool.Hint;
            }
            RefreshBuildingMode();
        }

        void StopOutline()
        {
            roomOutlineTool?.Cancel();
            roomOutlineTool=null;
            presetOwner=null;
            outlineTool?.Cancel();
            outlineTool=null;
            outlineHost=null;
            outlineDeck=null;

        }

        void PreviewOutline(ItemNode item,PlatformOutline shape)
        {
            outlineDeck.SetOutline(shape);
            owner.SyncPlatformChain(owner.Session.Document,item.id);
        }

        bool UpdateOutline()
        {
            bool handled=roomOutlineTool?.Update() ?? outlineTool.UpdateOutline();
            deleteOutlineNode.interactable=CanDeleteOutline;
            if(roomOutlineTool!=null && presetState!=owner.Session.StateId)ShowOutlinePresets(true);
            return handled;
        }
        bool DrawOutline()
        {
            if(!EditingCurve)return false;
            // Clip screen-space handles to the editable area, keeping their screen origin.
            var dock=(RectTransform)houseTools.transform;
            var corner=dock.TransformPoint(dock.rect.max);
            float left=houseTools.activeInHierarchy ? corner.x : 0;
            float top=Screen.height-corner.y;
            GUI.BeginGroup(new Rect(left,top,Screen.width-left,Screen.height-top));
            GUI.BeginGroup(new Rect(-left,-top,Screen.width,Screen.height));
            try { return roomOutlineTool?.Draw() ?? (outlineTool?.DrawOutline()==true); }
            finally { GUI.EndGroup();GUI.EndGroup(); }
        }
    }
}
