using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public class CurvePathEditorUI : SpecialEditorUIView
    {
        public Button editPath,remove,detach;
        public Button addPointsTool, editPointsTool, selectPathTool, deletePath;
        public GameObject pathActions;
        public CurveWidthSlider pathWidth;
        public Text widthValue, adjustmentCaption;
        public Text pointLabel;
        public GameObject pathPanel;
        [Header("Path tool presentation")]
        [SerializeField] Text heading, guidance;
        [SerializeField] Image headingIcon;
        [SerializeField] Button attachHouse;
        [SerializeField] GameObject pathTools, nodeActions, selectMark, addMark, editMark;
        public string placeHintKey = "path.end";
        private string placeHint => GameText.Get(placeHintKey);
        public string selectHintKey = "path.pick";
        private string selectHint => GameText.Get(selectHintKey);
        public string addHintKey = "path.insert";
        private string addHint => GameText.Get(addHintKey);
        public string editHintKey = "path.drag";
        private string editHint => GameText.Get(editHintKey);

        [SerializeField] Color activeFill = new Color32(243, 195, 105, 255);

        readonly Color[] restingFill = new Color[3], restingInk = new Color[3];
        Button[] modes;
        [SerializeField] Button moreTools;
        bool toolsOpen;
        CurvePathTool tool;
        private string Hint(bool selecting, bool adding, bool placing)
        {
            if (tool.EditingRailing && !adding)
            {
                return placing ? GameText.Get("CurvePathEditorUI.Hint") : (selecting ? GameText.Get("CurvePathEditorUI.Hint.2") : GameText.Get("CurvePathEditorUI.Hint.3"));
            }
            return placing ? placeHint : (selecting ? selectHint : (adding ? addHint : (tool.EditHint ?? editHint)));
        }

        bool selectingNow,addingNow,placingNow,attachNow;
        internal void ToggleInsertion()
        {
            if(!placingNow)(addingNow?editPointsTool:addPointsTool).onClick.Invoke();
        }
        internal void OpenDockTools()
        {
            if(placingNow)return;
            pathTools.SetActive(true);
            moreTools.gameObject.SetActive(false);
            deletePath.gameObject.SetActive(false);
        }


        private void ShowMode(int mode, bool active)
        {
            modes[mode].image.color = (active ? activeFill : restingFill[mode]);
        }
        public Button AttachHouseButton => attachHouse;
        internal void Present(bool selecting, bool adding, bool placing, bool attach)
        {
            selectingNow = selecting;
            addingNow = adding;
            placingNow = placing;
            attachNow = attach;
            ShowMode(0, selecting);
            ShowMode(1, adding);
            ShowMode(2, !adding && !selecting);
            pathTools.SetActive(!placing && toolsOpen);
            if (placing)
            {
                toolsOpen = false;
            }
            moreTools.gameObject.SetActive(!placing);
            var definition = tool.PathDefinition;
            heading.text = definition.displayName;
            headingIcon.sprite = definition.icon;
            headingIcon.preserveAspect = true;
            headingIcon.color = Color.white;
            IslandBuildingEditor.Caption(selectPathTool, Hint(selecting: true, adding: false, placing: false));
            IslandBuildingEditor.Caption(addPointsTool, Hint(selecting: false, adding: true, placing: false));
            IslandBuildingEditor.Caption(editPointsTool, Hint(selecting: false, adding: false, placing: false));
            deletePath.gameObject.SetActive(!placing && tool.HasPathTarget);
            deletePath.interactable = tool.CanUsePathActions;
            IslandBuildingEditor.Caption(deletePath, GameText.Get("CurvePathEditorUI.Present"));
            IslandBuildingEditor.Caption(moreTools, toolsOpen ? GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions") : GameText.Get("ui.tools"));
            selectMark.SetActive(selecting);
            addMark.SetActive(adding);
            editMark.SetActive(!selecting && !adding);
            RefreshGuidance();
            attachHouse.gameObject.SetActive(attach);
            nodeActions.SetActive(!selecting && (pointLabel.gameObject.activeSelf || attach || remove.gameObject.activeSelf || detach.gameObject.activeSelf));
        }
        public override void SetSelected(bool selected)
        {
            base.SetSelected(selected);
            editPath.gameObject.SetActive(selected);
        }

        public override void Bind(IslandBuildingEditor owner, SpecialBuildingHandler handler)
        {
            owner.RegisterRightPanel(pathPanel, BuildingPanelRow.Inspector);
            CurvePathBuildingHandler curvePathBuildingHandler = (CurvePathBuildingHandler)handler;
            tool = curvePathBuildingHandler.BindTool(this);
            tool.Bind(owner, curvePathBuildingHandler, this);
            moreTools.onClick.AddListener(delegate
            {
                toolsOpen = !toolsOpen;
                Present(selectingNow, addingNow, placingNow, attachNow);
            });
            modes = new Button[3] { selectPathTool, addPointsTool, editPointsTool };
            BuildActionIcon.Bind(selectPathTool, BuildActionIcon.Action.Select);
            BuildActionIcon.Bind(addPointsTool, BuildActionIcon.Action.Insert);
            BuildActionIcon.Bind(editPointsTool, BuildActionIcon.Action.Edit);
            BuildActionIcon.Bind(deletePath, BuildActionIcon.Action.Trash);
            BuildActionIcon.Bind(remove, BuildActionIcon.Action.Trash);
            IslandBuildingEditor.Caption(remove, GameText.Get("CurvePathEditorUI.Bind"));
            BuildActionIcon.Bind(detach, BuildActionIcon.Action.LinkOff);
            BuildActionIcon.Bind(editPath, BuildActionIcon.Action.Edit);
            ((RectTransform)pathPanel.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 322f);
            IslandBuildingEditor.TopLeft(heading, 38f, 0f, 164f, 34f);
            IslandBuildingEditor.TopLeft(deletePath, 205f, 0f, 40f, 34f);
            IslandBuildingEditor.TopLeft(moreTools, 252f, 0f, 43f, 34f);
            IslandBuildingEditor.TopLeft(pointLabel, 0f, 0f, 117f, 32f);
            IslandBuildingEditor.TopLeft(remove, 122f, 0f, 40f, 32f);
            IslandBuildingEditor.TopLeft(detach, 169f, 0f, 43f, 32f);
            IslandBuildingEditor.TopLeft(attachHouse, 169f, 0f, 43f, 32f);
            IslandBuildingEditor.TopLeft(adjustmentCaption, 0f, 0f, 120f, 30f);
            IslandBuildingEditor.TopLeft(widthValue, 122f, 0f, 90f, 30f);
            IslandBuildingEditor.TopLeft(pathWidth, 0f, 42f, 210f, 34f);
            BuildActionIcon.Bind(moreTools, BuildActionIcon.Action.Tools);
            BuildActionIcon.Bind(attachHouse, BuildActionIcon.Action.House);
            IslandBuildingEditor.Caption(attachHouse, GameText.Get("CurvePathEditorUI.Bind.2"));
            GameObject[] array = new GameObject[3] { selectMark, addMark, editMark };
            for (int i = 0; i < modes.Length; i++)
            {
                IslandBuildingEditor.TopLeft(modes[i], i * 73, 0f, 66f, 38f);
                IslandBuildingEditor.TopLeft(array[i].transform, 10f, 34f, 46f, 3f);
                restingFill[i] = modes[i].image.color;
            }
        }
        private void RefreshGuidance()
        {
            bool flag = placingNow || addingNow;
            guidance.gameObject.SetActive(flag);
            if (flag)
            {
                guidance.text = Hint(selectingNow, addingNow, placingNow);
            }
        }
    }
}
