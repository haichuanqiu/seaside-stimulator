using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class RoomPlatformOutlineController
    {
        readonly HouseEditorUI _owner;
        internal RoomPlatformOutlineController(HouseEditorUI _owner) => this._owner = _owner;

        internal void DeleteOutlineSelection() { if(_owner.roomOutlineTool!=null)_owner.roomOutlineTool.DeleteSelected();else _owner.outlineTool?.DeleteSelected(); }
        RuntimeCutSurface outlineDeck;
        OutlinePresetPalette palette;
        internal void BindOutlinePresets()
        {
            palette=new OutlinePresetPalette(_owner.replacementPanel.transform,_owner.adjustTab,20,110,i=>{
                if(_owner.roomOutlineTool!=null)_owner.roomOutlineTool.ApplyPreset(HouseOutlinePreset.Shapes[i]);
                else _owner.outlineTool?.Preset(i);
            });
        }

        internal void ShowOutlinePresets(bool visible)
        {
            if(!visible){palette.Hide();return;}
            var doc=_owner.owner.Session.Document;
            if(doc.Find(_owner.outlineHost) is HouseBlockNode block)
                palette.Show(_owner.roomOutlineTool,_owner.owner.Session.StateId,block.footprint??HouseFootprint.Rectangle);
            else palette.Show(_owner.outlineTool,_owner.owner.Session.StateId);
        }

        internal void ToggleOutline()
        {
            if(_owner.outlineHost!=null) StopOutline();
            else if(_owner.owner.TryGetNodeObject(_owner.selectedStructureId,out var root))
            {
                if(_owner.owner.Session.Document.Find(_owner.selectedStructureId) is HouseBlockNode block)
                {
                    var room=root.GetComponentInChildren<HouseBlockView>();
                    if(!room)return;
                    _owner.measurementsOpen=_owner.treeOpen=false;
                    _owner.outlineHost=block.id;
                    _owner.roomOutlineTool=new HouseOutlineTool(_owner.owner,_owner.outlineHost,edited=>
                    {
                        _owner.fixtureCache.Restore(_owner.owner,edited.id,true);
                        _owner.houseHandler.RefreshFloorCuts(_owner.houseId,edited.floorIndex);
                    });
                    _owner.owner.status.text=string.Empty;
                    _owner.RefreshBuildingMode();
                    return;
                }
                outlineDeck=root.GetComponentInChildren<RuntimeCutSurface>();
                if (!outlineDeck) return;
                _owner.measurementsOpen = _owner.treeOpen = false;
                _owner.outlineHost=_owner.selectedStructureId;
                _owner.outlineTool=new OutlineEditTool(_owner.owner,_owner.outlineHost,outlineDeck.transform,PreviewOutline,(item,result)=>
                    _owner.owner.Session.Execute(GameText.Get("HouseEditorUI.PlatformOutline.ToggleOutline.2"),doc=>{
                        var platform=(ItemNode)doc.Require(item.id);
                        platform.RequirePart<OutlinePart>().shape =result;
                    }));
                _owner.owner.status.text=string.Empty;
            }
            _owner.RefreshBuildingMode();
        }

        internal void StopOutline()
        {
            _owner.roomOutlineTool?.Cancel();
            _owner.roomOutlineTool=null;
            palette.Hide();
            _owner.outlineTool?.Cancel();
            _owner.outlineTool=null;
            _owner.outlineHost=null;
            outlineDeck=null;

        }

        void PreviewOutline(ItemNode item,PlatformOutline shape)
        {
            outlineDeck.SetOutline(shape);
            _owner.owner.SyncPlatformChain(_owner.owner.Session.Document,item.id);
        }

        internal bool UpdateOutline()
        {
            bool handled=_owner.roomOutlineTool?.Update() ?? _owner.outlineTool.UpdateOutline();
            _owner.deleteOutlineNode.interactable=_owner.CanDeleteOutline;
            ShowOutlinePresets(true);
            return handled;
        }
        internal bool DrawOutline()
        {
            if(!_owner.EditingCurve)return false;
            // Clip screen-space handles to the editable area, keeping their screen origin.
            var dock=(RectTransform)_owner.houseTools.transform;
            var corner=dock.TransformPoint(dock.rect.max);
            float left=_owner.houseTools.activeInHierarchy ? corner.x : 0;
            float top=Screen.height-corner.y;
            GUI.BeginGroup(new Rect(left,top,Screen.width-left,Screen.height-top));
            GUI.BeginGroup(new Rect(-left,-top,Screen.width,Screen.height));
            try { return _owner.roomOutlineTool?.Draw() ?? (_owner.outlineTool?.DrawOutline()==true); }
            finally { GUI.EndGroup();GUI.EndGroup(); }
        }
    }
}
