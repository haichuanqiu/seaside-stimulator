using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkEditorUI : SpecialEditorUIView
    {
        public Button editPath,remove,detach;
        public Button addPointsTool, editPointsTool, selectPathTool, deletePath;
        public GameObject pathActions;
        public BoardwalkWidthSlider pathWidth;
        public Text widthValue, adjustmentCaption;
        public Text pointLabel;
        public GameObject pathPanel;
        [Header("Path tool presentation")]
        [SerializeField] Text heading, guidance;
        [SerializeField] Button attachHouse;
        [SerializeField] GameObject pathTools, nodeActions, selectMark, addMark, editMark;
        [SerializeField] string placeHint = "移动鼠标定位末端，单击落点";
        [SerializeField] string selectHint = "点选整段路径，可调整或删除";
        [SerializeField] string addHint = "按住路径并拖动，插入控制点";
        [SerializeField] string editHint = "拖动节点调整路径";

        [SerializeField] Color activeFill = new Color32(243, 195, 105, 255);
        [SerializeField] Color activeInk = new Color32(47, 52, 39, 255);
        readonly Color[] restingFill = new Color[3], restingInk = new Color[3];
        Button[] modes;
        [UnityEngine.Serialization.FormerlySerializedAs("close")]
        [SerializeField] Button moreTools;
        bool toolsOpen;
        BoardwalkPathEditor pathEditor;
        bool selectingNow,addingNow,placingNow,attachNow;
        Text[] captions;

        void ShowMode(int mode, bool active)
        {
            modes[mode].image.color = active ? activeFill : restingFill[mode];
            captions[mode].color = active ? activeInk : restingInk[mode];
        }
        public Button AttachHouseButton => attachHouse;
        internal void Present(bool selecting, bool adding, bool placing, bool attach)
        {
            selectingNow=selecting; addingNow=adding; placingNow=placing; attachNow=attach;
            ShowMode(0, selecting);
            ShowMode(1, adding);
            ShowMode(2, !adding && !selecting);
            pathTools.SetActive(!placing && (toolsOpen || selecting || adding));
            if (placing) toolsOpen = false;
            moreTools.gameObject.SetActive(!placing);
            bool rail = pathEditor.EditingRailing;
            heading.text = rail ? "栏杆编辑" : "路径编辑";
            deletePath.gameObject.SetActive(!placing && pathEditor.HasPathTarget);
            deletePath.interactable = pathEditor.CanUsePathActions;
            IslandBuildingEditor.Caption(deletePath,rail ? "拆除栏杆" : "拆除路径");
            IslandBuildingEditor.Caption(moreTools,toolsOpen ? "收起工具" : "路径工具");
            selectMark.SetActive(selecting);
            addMark.SetActive(adding);
            editMark.SetActive(!selecting && !adding);
            guidance.text = pathEditor.EditingRailing && !adding
                ? placing ? "点击终点 · Esc 取消这段栏杆" : selecting ? "点选栏杆，调整偏移或拆除" : "拖动节点调弯 · 点柱子上的加号接出分支"
                : placing ? placeHint : selecting ? selectHint : adding ? addHint : editHint;
            attachHouse.gameObject.SetActive(attach);
            nodeActions.SetActive(!selecting && (pointLabel.gameObject.activeSelf || attach ||
                remove.gameObject.activeSelf || detach.gameObject.activeSelf));
        }
        public override void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler)
        {
            moreTools.onClick.AddListener(() =>
            {
                toolsOpen=!toolsOpen;
                Present(selectingNow,addingNow,placingNow,attachNow);
            });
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
            pathEditor=editor;
            editor.view=this;
            attachHouse.onClick.AddListener(editor.ToggleHouseMenu);
            editor.panel=pathPanel;
            editor.remove=remove;editor.detach=detach;
            editor.width=pathWidth;editor.widthValue=widthValue;editor.pointLabel=pointLabel;
            editor.addPointsTool=addPointsTool;editor.editPointsTool=editPointsTool;
            editor.selectPathTool=selectPathTool;editor.deletePath=deletePath;editor.pathActions=pathActions;
            editor.BindUI();
            editPath.onClick.AddListener(boardwalk.ResumePointEditing);
        }
    }
}
