using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    public abstract class CurvePathBuildingHandler : SpecialBuildingHandler
    {
        string pausedId;
        internal abstract CurvePathTool Tool { get; }
        internal abstract CurvePathTool BindTool(CurvePathEditorUI view);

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
            if (pausedId != node.id)
            {
                pausedId = null;
                Tool.Select(node.id);
            }
            UI.SetSelected(!IsEditing);
        }

        public void PausePointEditing()
        {
            pausedId = Owner.SelectedId;
            Tool.End();
            Owner.RefreshSelection();
            Owner.ReportDetailReturn("布置");
        }

        public void ResumePointEditing()
        {
            pausedId = null;
            Owner.RefreshSelection();
        }

        public override void CloseEditor()
        {
            pausedId = null;
            if (Tool && Tool.IsEditing) Tool.End();
        }
        public override bool BeginPlacedItemEdit(BuildingDefinition definition)
        {
            Tool.SelectLastEndpoint();
            return IsEditing;
        }
    }
}
