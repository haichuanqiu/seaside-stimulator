using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkEditorUI : SpecialEditorUIView
    {
        public Button editPath,close,previous,next,insert,remove,apply,detach,returnToPrevious;
        public InputField x,y,z,width;
        public Text pointLabel;
        public GameObject pathPanel;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            var boardwalk=(BoardwalkBuildingHandler)handler;
            boardwalk.editBoardwalk=editPath;
            var editor=boardwalk.boardwalkEditor;
            editor.panel=pathPanel;editor.close=close;editor.previous=previous;editor.next=next;
            editor.insert=insert;editor.remove=remove;editor.apply=apply;editor.detach=detach;
            editor.returnToPrevious=returnToPrevious;
            editor.x=x;editor.y=y;editor.z=z;editor.width=width;editor.pointLabel=pointLabel;
            editor.BindUI();
            editPath.onClick.AddListener(()=>{owner.propertiesPanel.SetActive(false);editor.Begin();});
        }
    }
}
