using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class HouseEaveAdjustmentPanel : HouseAdjustmentPanel
    {
        public Button editControlPoints;
        public Text editControlPointsLabel;
        public override void Bind(HouseEditorUI editor)
        {
            base.Bind(editor);
            editControlPoints.onClick.AddListener(editor.ToggleEaveControlPoints);
        }
        public override void Present(HouseEditorUI editor)
        {
            if(editControlPointsLabel)editControlPointsLabel.text=editor.EditingEaves?"完成屋檐控制点":"编辑屋檐控制点";
        }
    }
}
