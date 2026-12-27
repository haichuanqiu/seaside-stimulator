using System;
using System.Globalization;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public abstract class CurvePathTool : MonoBehaviour
    {
        public IslandBuildingEditor owner;
        public CurvePathEditorUI Controls { get; private set; }
        protected CurvePathEditorUI view => Controls;
        CurvePathBuildingHandler handler;
        protected string editingId, pickedPathId;
        protected bool selectingPath, addingPoints, dragging, adjustingWidth;
        int displayedKnotCount;
        protected int index = -1, openedFrame;
        public bool IsEditing => owner && Controls && handler && owner.Session?.Document != null && !string.IsNullOrEmpty(editingId);
        public bool HasSelectedPath => selectingPath && pickedPathId != null;
        internal bool HasPathTarget => IsEditing && owner.Session?.Document.Find(editingId) != null && (!selectingPath || HasSelectedPath);
        internal bool CanUsePathActions => HasPathTarget && !dragging && !PlacingEndpoint && !adjustingWidth;
        internal bool HighlightWholePath => HasSelectedPath || (CanUsePathActions && index < 0);
        public virtual bool PlacingEndpoint => false;
        internal virtual bool EditingRailing => false;
        internal virtual string EditHint => null;
        protected virtual string HostAfterRemoval => owner.Session.Document.Find(editingId)?.parentId;
        protected virtual string PointKey => null;
        protected virtual int ResolvePoint(string key, int fallback) => fallback;
        protected abstract void Refresh();
        protected abstract void CancelGesture();
        protected virtual void EndTools() { }
        protected abstract void RemovePoint();
        protected abstract void DetachPoint();
        protected abstract float Adjustment { get; }
        protected abstract Vector2 AdjustmentRange { get; }
        protected abstract void ApplyAdjustment(BuildingDocument document,string id,float value);
        protected abstract void PreviewAdjustment(float value);
        protected virtual void ResetAdjustmentPreview() => PreviewAdjustment(Adjustment);
        bool configuringSlider;
        float pendingWidth;

        void BeginWidthAdjustment()
        {
            if (!HasSelectedPath || dragging) return;
            pendingWidth = Adjustment;
            adjustingWidth = true;
        }

        void ChangeWidth(float value)
        {
            if (configuringSlider || !HasSelectedPath || dragging) return;
            var slider = view.pathWidth;
            pendingWidth = Mathf.Clamp(Mathf.Round(value * 10f) * .1f,slider.minValue,slider.maxValue);
            slider.SetValueWithoutNotify(pendingWidth);
            ShowWidth(pendingWidth);
            if (adjustingWidth) PreviewAdjustment(pendingWidth);
            else CommitWidth();
        }

        void EndWidthAdjustment()
        {
            if (!adjustingWidth) return;
            adjustingWidth = false;
            CommitWidth();
        }

        void CommitWidth()
        {
            if (!HasSelectedPath) return;
            string id = pickedPathId;
            float value = pendingWidth;
            try
            {
                if (!Mathf.Approximately(Adjustment,value))
                    owner.Session.Execute(EditingRailing ? GameText.Get("CurvePathTool.CommitWidth") : GameText.Get("CurvePathTool.CommitWidth.2"),doc => ApplyAdjustment(doc,id,value));
            }
            catch (InvalidOperationException error)
            {
                ResetAdjustmentPreview();
                owner.status.text = error.Message;
            }
            Refresh();
        }

        protected void CancelWidthAdjustment()
        {
            if (!adjustingWidth) return;
            adjustingWidth = false;
            if (owner.Session?.Document.Find(editingId) != null) ResetAdjustmentPreview();
        }

        protected virtual bool CloseExtraTool() => false;

        internal readonly struct SelectionBookmark
        {
            readonly string pathId, pointKey;
            readonly int point;
            readonly bool whole, insert;
            internal SelectionBookmark(CurvePathTool tool)
            {
                pathId = tool.editingId;
                pointKey = tool.PointKey;
                point = tool.index;
                whole = tool.selectingPath;
                insert = tool.addingPoints;
            }
            internal void Restore(CurvePathTool tool)
            {
                if (!tool || pathId == null || tool.editingId != pathId) return;
                tool.SetMode(whole,insert);
                tool.index = tool.ResolvePoint(pointKey,point);
                tool.Refresh();
            }
        }

        internal void Bind(IslandBuildingEditor editor, CurvePathBuildingHandler pathHandler, CurvePathEditorUI panel)
        {
            owner = editor;
            handler = pathHandler;
            Controls = panel;
            panel.editPath.onClick.AddListener(handler.ResumePointEditing);
            panel.selectPathTool.onClick.AddListener(() => SetMode(true,false));
            panel.addPointsTool.onClick.AddListener(() => SetMode(false,true));
            panel.editPointsTool.onClick.AddListener(() => SetMode(false,false));
            panel.deletePath.onClick.AddListener(DeletePath);
            panel.remove.onClick.AddListener(RemovePoint);
            panel.detach.onClick.AddListener(DetachPoint);
            panel.pathWidth.BeginAdjustment += BeginWidthAdjustment;
            panel.pathWidth.EndAdjustment += EndWidthAdjustment;
            panel.pathWidth.onValueChanged.AddListener(ChangeWidth);
            panel.pathPanel.SetActive(false);
        }

        internal void Select(string id)
        {
            if (editingId != id)
            {
                bool opening = !IsEditing;
                CancelGesture();
                editingId = id;
                if (opening) selectingPath = addingPoints = false;
                pickedPathId = selectingPath ? id : null;
                index = -1;
                openedFrame = Time.frameCount;
                SelectionChanged();
                view.pathPanel.SetActive(true);
            }
            Refresh();
        }
        protected virtual void SelectionChanged() { }
        public void End()
        {
            CancelGesture();
            EndTools();
            editingId = pickedPathId = null;
            index = -1;
            if (view) view.pathPanel.SetActive(false);
        }

        void SetMode(bool whole, bool insert)
        {
            if (!IsEditing || PlacingEndpoint) return;
            CancelGesture();
            CloseExtraTool();
            // Keep the active knot while the whole path is selected.
            selectingPath = whole;
            addingPoints = insert;
            pickedPathId = whole ? editingId : null;
            Refresh();
        }

        protected void ShowWidth(float value) =>
            view.widthValue.text = value.ToString("0.0",CultureInfo.InvariantCulture) + " m";

        protected void Present(int knot, int count, bool bound, bool attach = false)
        {
            displayedKnotCount=count;
            bool showNode = !selectingPath && knot >= 0;
            view.pointLabel.gameObject.SetActive(showNode);
            if (showNode) view.pointLabel.text = GameText.Format("CurvePathTool.Present", knot + 1, count) + (bound ? GameText.Get("CurvePathTool.Present.2") : "");
            view.remove.gameObject.SetActive(showNode && count > 2);
            view.detach.gameObject.SetActive(showNode && bound);
            view.remove.interactable = view.detach.interactable = view.pathWidth.interactable = !dragging;
            view.selectPathTool.interactable = view.editPointsTool.interactable = view.addPointsTool.interactable = !PlacingEndpoint;
            view.pathActions.SetActive(HasSelectedPath);
            if (HasSelectedPath && !adjustingWidth)
            {
                configuringSlider = true;
                var limits = AdjustmentRange;
                view.pathWidth.minValue = limits.x;
                view.pathWidth.maxValue = limits.y;
                view.pathWidth.SetValueWithoutNotify(Adjustment);
                configuringSlider = false;
                ShowWidth(Adjustment);
            }
            view.Present(selectingPath,addingPoints,PlacingEndpoint,attach);
            owner.RefreshPathShortcuts(this);
        }

        protected void DeletePath()
        {
            if (!CanUsePathActions) return;
            var host = HostAfterRemoval;
            bool rail = EditingRailing;
            try
            {
                owner.Layout.Remove(editingId);
                if (owner.Session.Document.Find(host) != null) owner.SelectNode(host);
                owner.status.text = rail ? GameText.Get("CurvePathTool.DeletePath") : GameText.Get("CurvePathTool.DeletePath.2");
            }
            catch (InvalidOperationException error) { owner.status.text = error.Message; }
        }

        internal abstract bool CapturesDrag(Vector2 pixel);
        internal abstract bool ContextCorner(Vector2 press,Vector2 release);
        protected virtual void BeforeInput() { }
        protected virtual bool EditHeightHandle(IslandPointer mouse,Vector2 pointer,bool overUI)=>false;
        protected abstract void EditPath(IslandPointer mouse, Vector2 pointer, Ray ray, bool overUI);
        protected void Update()
        {
            if (!IsEditing || !owner.sceneCamera || !owner.SelectedObject || owner.Session?.Document.Find(editingId) == null) return;
            BeforeInput();
            if (openedFrame == Time.frameCount) return;
            if (HandleKeyboard()) { owner.ConsumeCurveInput(); return; }
            var mouse = IslandPointer.current;
            if (mouse == null || adjustingWidth) return;
            if (IslandPointer.Mobile && mouse.canceled)
            {
                // Placing a free endpoint is a tool mode. Pinching must not undo the path.
                if (dragging && !PlacingEndpoint) { CancelInput(); Refresh(); }
                return;
            }
            var pointer = mouse.position.ReadValue();
            var ray = owner.sceneCamera.ScreenPointToRay(pointer);
            bool overUI = owner.PointerInsideHandbook(pointer) || (IslandPointer.OverUI);
            if(EditHeightHandle(mouse,pointer,overUI)){owner.ConsumeCurveInput();return;}
            if (selectingPath)
            {
                if (mouse.leftButton.wasPressedThisFrame && !overUI) PickPath(ray);
                return;
            }
            EditPath(mouse,pointer,ray,overUI);
        }

        bool HandleKeyboard()
        {
            if (owner.HandbookOpen && owner.HandleHandbookEscape()) return true;
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            var focus = EventSystem.current?.currentSelectedGameObject;
            if (focus && focus.TryGetComponent<InputField>(out var field) && field.isFocused) return false;
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (dragging || adjustingWidth) { CancelInput(); if (IsEditing) Refresh(); }
                else if (HasSelectedPath) { pickedPathId = null; Refresh(); }
                else if (selectingPath || addingPoints) SetMode(false,false);
                else if (!CloseExtraTool()) handler.PausePointEditing();
                return true;
            }
            if (owner.IsHistoryShortcut(keyboard))
            {
                if (dragging || adjustingWidth) CancelInput();
                else owner.HandleHistoryShortcut(keyboard, editingControls:true);
                if (IsEditing) Refresh();
                return true;
            }
            if (!CanUsePathActions || !CurveScreenHandles.DeletePressed) return false;
            if (index < 0 || selectingPath || displayedKnotCount == 2) DeletePath();
            else if (view.remove.gameObject.activeSelf) RemovePoint();
            return true;
        }
        protected virtual void CancelInput() => CancelGesture();

        protected void PickPath(Ray ray)
        {
            pickedPathId = null;
            var path = owner.PickCurvePath(ray,out _);
            if (path != null)
            {
                owner.SelectNode(path.id);
                if (owner.SelectedId == path.id && owner.HandlerFor(path.AssetId) is CurvePathBuildingHandler next && next.IsEditing)
                    next.Tool.SetMode(true,false);
            }
            if (IsEditing) Refresh();
        }
        internal BuildingDefinition PathDefinition => owner.FindDefinition(owner.Session?.Document.Find(editingId)?.AssetId ?? handler.DefinitionId);

        protected abstract int LastEndpointIndex { get; }

        internal void SelectLastEndpoint()
        {
            if (IsEditing && !(editingId != owner.SelectedId))
            {
                selectingPath = (addingPoints = false);
                pickedPathId = null;
                index = LastEndpointIndex;
                openedFrame = Time.frameCount;
                Refresh();
            }
        }
    }
}
