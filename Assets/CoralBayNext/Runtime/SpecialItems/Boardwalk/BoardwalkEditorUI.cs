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
        public Text widthValue, adjustmentCaption;
        public Text pointLabel;
        public GameObject pathPanel;
        [Header("Path tool presentation")]
        [SerializeField] Text guidance;
        [SerializeField] Button attachHouse;
        [SerializeField] GameObject pathTools, nodeActions, selectMark, addMark, editMark;
        [SerializeField] string placeHint = "移动鼠标定位末端，单击落点";
        [SerializeField] string selectHint = "点击一段栈道，调整宽度或拆除";
        [SerializeField] string addHint = "按住路径并拖动，插入控制点";
        [SerializeField] string editHint = "拖动节点调整路径";

        [SerializeField] Color activeFill = new Color32(243, 195, 105, 255);
        [SerializeField] Color activeInk = new Color32(47, 52, 39, 255);
        readonly Color[] restingFill = new Color[3], restingInk = new Color[3];
        Button[] modes;
        Text[] captions;

        void ShowMode(int mode, bool active)
        {
            modes[mode].image.color = active ? activeFill : restingFill[mode];
            captions[mode].color = active ? activeInk : restingInk[mode];
        }
        public Button AttachHouseButton => attachHouse;
        internal void Present(bool selecting, bool adding, bool placing, bool attach)
        {
            ShowMode(0, selecting);
            ShowMode(1, adding);
            ShowMode(2, !adding && !selecting);
            pathTools.SetActive(!placing);
            selectMark.SetActive(selecting);
            addMark.SetActive(adding);
            editMark.SetActive(!selecting && !adding);
            guidance.text = placing ? placeHint : selecting ? selectHint : adding ? addHint : editHint;
            attachHouse.gameObject.SetActive(attach);
            nodeActions.SetActive(!selecting && (pointLabel.gameObject.activeSelf || attach ||
                remove.gameObject.activeSelf || detach.gameObject.activeSelf));
        }
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            modes = new[] { selectPathTool, addPointsTool, editPointsTool };
            captions = new Text[modes.Length];
            for (int i = 0; i < modes.Length; i++)
            {
                captions[i] = modes[i].GetComponentInChildren<Text>(true);
                restingInk[i] = captions[i].color;
                restingFill[i] = modes[i].image.color;
            }
            var boardwalk=(BoardwalkBuildingHandler)handler;
            boardwalk.editBoardwalk=editPath;
            var editor=boardwalk.boardwalkEditor;
            editor.view=this;
            attachHouse.onClick.AddListener(editor.ToggleHouseMenu);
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
