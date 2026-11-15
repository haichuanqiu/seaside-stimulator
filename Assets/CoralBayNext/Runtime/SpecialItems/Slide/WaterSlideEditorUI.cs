using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class WaterSlideEditorUI : SpecialEditorUIView
    {
        public Button editPath,close,previous,next,apply,insert,remove;
        public InputField x,y,z,width;
        public Text pointLabel;
        public GameObject pathPanel;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            var editor=owner.GetComponent<WaterSlidePathEditor>();
            editor.editSlide=editPath;editor.slideClose=close;editor.slidePrevious=previous;editor.slideNext=next;
            editor.slideApply=apply;editor.slideInsert=insert;editor.slideRemove=remove;
            editor.slideX=x;editor.slideY=y;editor.slideZ=z;editor.slideWidth=width;
            editor.slidePointLabel=pointLabel;editor.slidePanel=pathPanel;editor.BindUI();
        }
    }
}
