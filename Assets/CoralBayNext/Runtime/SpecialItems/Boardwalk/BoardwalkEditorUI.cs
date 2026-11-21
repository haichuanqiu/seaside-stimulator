using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkEditorUI : SpecialEditorUIView
    {
        public Button editPath,close,remove,detach;
        public Button addPointsTool, editPointsTool, selectPathTool, deletePath;
        public GameObject pathActions;
        public BoardwalkWidthSlider pathWidth;
        public Text widthValue;
        public Text pointLabel;
        public GameObject pathPanel;
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            var boardwalk=(BoardwalkBuildingHandler)handler;
            boardwalk.editBoardwalk=editPath;
            var editor=boardwalk.boardwalkEditor;
            editor.panel=pathPanel;editor.close=close;
            editor.remove=remove;editor.detach=detach;
            editor.width=pathWidth;editor.widthValue=widthValue;editor.pointLabel=pointLabel;
            editor.addPointsTool=addPointsTool;editor.editPointsTool=editPointsTool;
            editor.selectPathTool=selectPathTool;editor.deletePath=deletePath;editor.pathActions=pathActions;
            editor.BindUI();
            editPath.onClick.AddListener(boardwalk.ResumePointEditing);
        }
    }
}
