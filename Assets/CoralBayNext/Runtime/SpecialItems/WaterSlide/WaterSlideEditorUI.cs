using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class WaterSlideEditorUI : SpecialEditorUIView
    {
        public Button editPath,close,previous,next,insert,remove;
        public InputField x,y,z,width;
        public Text pointLabel;
        public GameObject pathPanel;
        public override void Bind(IslandBuildingEditor owner, SpecialBuildingHandler handler)
        {
            owner.RegisterRightPanel(pathPanel, BuildingPanelRow.Inspector);
            PathPointPanel.Bind(pathPanel, pointLabel, previous, next, insert, remove, close, precisionDetails);
            BuildActionIcon.Bind(editPath, BuildActionIcon.Action.Edit);
            BuildActionIcon.Bind(insert, BuildActionIcon.Action.Insert);
            BuildActionIcon.Bind(remove, BuildActionIcon.Action.Trash);
            WaterSlidePathEditor component = owner.GetComponent<WaterSlidePathEditor>();
            component.editSlide = editPath;
            component.slideClose = close;
            component.slidePrevious = previous;
            component.slideNext = next;
            component.slideInsert = insert;
            component.slideRemove = remove;
            component.slideX = x;
            component.slideY = y;
            component.slideZ = z;
            component.slideWidth = width;
            component.slidePointLabel = pointLabel;
            component.slidePanel = pathPanel;
            component.BindUI();
        }
        public Behaviour[] precisionDetails;
    }
}
