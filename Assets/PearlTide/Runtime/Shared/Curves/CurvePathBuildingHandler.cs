using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public abstract class CurvePathBuildingHandler : SpecialBuildingHandler
    {
        string pausedId;
        CurvePathTool.SelectionBookmark pausedPoint;
        internal abstract CurvePathTool Tool { get; }
        internal abstract CurvePathTool BindTool(CurvePathEditorUI view);

        public override bool CapturesDrag(UnityEngine.Vector2 pixel)=>Tool.CapturesDrag(pixel);
        public override bool IsEditing => Tool && Tool.IsEditing;

        public override void RefreshSelection(BuildingNode node)
        {
            if (!Supports(node)) { CloseEditor(); return; }
            if (Owner.IsPlacing)
            {
                if (IsEditing) Tool.End();
                UI.SetSelected(false);
                return;
            }
            if (pausedId != node.id && Owner.QuickMode && !Owner.PathGrid && !IsEditing) pausedId=node.id;
            if (pausedId != node.id)
            {
                pausedId = null;
                Tool.Select(node.id);
            }
            UI.SetSelected(!IsEditing);
        }

        public void PausePointEditing()
        {
            if(!IsEditing)return;
            pausedPoint=new CurvePathTool.SelectionBookmark(Tool);
            pausedId = Owner.SelectedId;
            Tool.End();
            Owner.RefreshSelection();
            Owner.ReportDetailReturn(GameText.Get("CurvePathBuildingHandler.PausePointEditing"));
        }

        public void ResumePointEditing()
        {
            pausedId = null;
            if(!IsEditing && Owner.SelectedId!=null)Tool.Select(Owner.SelectedId);
            Owner.RefreshSelection();
            pausedPoint.Restore(Tool);
            pausedPoint=default;
        }

        public override void CloseEditor()
        {
            pausedId = null;
            pausedPoint=default;
            if (Tool && Tool.IsEditing) Tool.End();
        }
        public override bool BeginPlacedItemEdit(BuildingDefinition definition)
        {
            Tool.SelectLastEndpoint();
            return IsEditing;
        }
    }
}
