using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class YachtEditorUI : SpecialEditorUIView
    {
        public Button editPath,close,previous,next,apply,insert,remove;
        public InputField x,z,speed;
        public Text pointLabel;
        public GameObject pathPanel;
        YachtRouteEditor routeEditor;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            routeEditor=owner.GetComponent<YachtRouteEditor>();routeEditor.Bind(this);
        }
        public override void SetSelected(bool selected)
        {
            bool editing=routeEditor&&routeEditor.IsEditing;
            base.SetSelected(selected&&!editing);
            if(editPath)editPath.gameObject.SetActive(selected&&!editing);
        }
    }
}
