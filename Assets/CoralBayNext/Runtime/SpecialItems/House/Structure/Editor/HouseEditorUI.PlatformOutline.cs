using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class HouseEditorUI
    {
        string outlineHost;
        OutlineEditTool outlineTool;
        RuntimeCutSurface outlineDeck;

        void ToggleOutline()
        {
            if(outlineHost!=null) StopOutline();
            else if(owner.TryGetNodeObject(selectedStructureId,out var root))
            {
                outlineDeck=root.GetComponentInChildren<RuntimeCutSurface>();
                if (!outlineDeck) return;
                measurementsOpen = treeOpen = false;
                outlineHost=selectedStructureId;
                outlineTool=new OutlineEditTool(owner,outlineHost,outlineDeck.transform,PreviewOutline,(item,result)=>
                    owner.Session.Execute("调整平台轮廓",doc=>{
                        var platform=(ItemNode)doc.Require(item.id);
                        platform.platformOutline=result;
                    }));
                owner.status.text="拖动圆点调整平台轮廓，点击边缘的加号插入节点。选中节点后按 Delete 删除，Esc 退出。";
            }
            RefreshBuildingMode();
        }

        void StopOutline()
        {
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
            bool handled=outlineTool.UpdateOutline();
            deleteOutlineNode.interactable=outlineTool?.CanDeleteSelection==true;
            return handled;
        }
        bool DrawOutline()=>outlineTool?.DrawOutline()==true;
    }
}
