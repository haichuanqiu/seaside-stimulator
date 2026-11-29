using System.Linq;
using System;
using System.Globalization;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkPathEditor:MonoBehaviour
    {
        public IslandBuildingEditor owner;
        [NonSerialized] internal BoardwalkEditorUI view;
        [System.NonSerialized] public GameObject panel;
        [System.NonSerialized] public Button remove,detach;
        [System.NonSerialized] public BoardwalkWidthSlider width;
        [NonSerialized] public Text widthValue;
        bool adjustingWidth, widthChanged;
        float pendingWidth;
        [System.NonSerialized] public Text pointLabel;
        [NonSerialized] public Button addPointsTool, editPointsTool;
        bool addingPoints, selectingPath;
        string pickedPathId;
        [NonSerialized] public Button selectPathTool, deletePath;
        [NonSerialized] public GameObject pathActions;
        public bool HasSelectedPath => selectingPath && pickedPathId != null;
        internal string GuideSelectionId => selectingPath ? pickedPathId : editingId;
        [NonSerialized] BoardwalkPointData insertedPoint;
        int insertionSegment;
        float insertionParameter;

        public bool IsEditing{get;private set;}
        int openedFrame;
        const float BranchHoverRange = 42f;
        const float BranchClickRange = 16f;
        string branchHoverPathId;
        Vector3 branchHoverPosition;
        Vector3? insertHint;
        float branchHoverAmount;
        BoardwalkNode hoveredPointPath;
        int hoveredPointIndex;
        Vector3 hoveredPointPosition;
        BuildingDocument networkDocument;
        string networkSelection;
        readonly List<BoardwalkNode> connectedPaths = new List<BoardwalkNode>();
        string editingId;int index;bool dragging,moved,placingEndpoint;Plane plane;Vector3 start,hitStart,preview;[NonSerialized] PathAnchorReference pendingAnchor;
        CurveScreenHandles.HeightDrag pointHeight;
        bool raisingPoint;
        bool CanRaisePoint => index>=0 && index<Current.points.Count && !BoundPoint &&
            !owner.Anchors.IsFlagstone(Current) && Current.curve is not OffsetBezierPath { fittedToEdge:true };
        bool houseMenuOpen;
        BuildingDocument previewDocument;
        public bool PlacingEndpoint => placingEndpoint;
        internal bool EditingRailing => Current?.IsRailing == true;
        internal bool HasPathTarget => IsEditing && Current != null && (!selectingPath || HasSelectedPath);
        internal bool CanUsePathActions => HasPathTarget && !dragging && !placingEndpoint && !adjustingWidth;
        internal bool HighlightWholePath => HasSelectedPath || (CanUsePathActions && index < 0);
        internal readonly struct SelectionBookmark
        {
            readonly string pathId, pointId;
            readonly bool whole, insert;

            internal SelectionBookmark(BoardwalkPathEditor editor)
            {
                pathId = editor.editingId;
                pointId = editor.index >= 0 ? editor.Current.points[editor.index].id : null;
                whole = editor.selectingPath;
                insert = editor.addingPoints;
            }

            internal void Restore(BoardwalkPathEditor editor)
            {
                if (pathId == null || !editor || !editor.IsEditing || editor.Current?.id != pathId) return;
                editor.selectingPath = whole;
                editor.pickedPathId = whole ? pathId : null;
                editor.addingPoints = insert;
                var selectedPoint = pointId;
                editor.index = editor.Current.points.FindIndex(p => p.id == selectedPoint);
                editor.Refresh();
            }
        }
        public BoardwalkEditorUI Controls => view;
        public bool EndpointSelected=>IsEditing&&Current!=null&&(index==0||index==Current.points.Count-1);
        BoardwalkNode Current=>owner.Session?.Document.Find(editingId) as BoardwalkNode;
        bool BoundPoint=>index >= 0 && Current?.points[index].target!=null;
        public void BindUI()
        {
            if (addPointsTool) addPointsTool.onClick.AddListener(() => SetAddPoints(true));
            if (editPointsTool) editPointsTool.onClick.AddListener(() => SetAddPoints(false));
            selectPathTool.onClick.AddListener(SelectPathMode);
            deletePath.onClick.AddListener(DeleteSelectedPath);
            width.BeginAdjustment += BeginWidthAdjustment;
            width.EndAdjustment += EndWidthAdjustment;
            width.onValueChanged.AddListener(ChangeWidth);
            remove.onClick.AddListener(() => Run(Remove));
            detach.onClick.AddListener(() => Run(Detach));
            panel.SetActive(false);
        }
        public void Begin(){if(!(owner.Session?.Document.Find(owner.SelectedId) is BoardwalkNode n))return;addingPoints=selectingPath=false;pickedPathId=null;editingId=n.id;insertedPoint=null;placingEndpoint=dragging=false;index=-1;IsEditing=true;openedFrame=Time.frameCount;panel.SetActive(true);Refresh();}
        public void SelectionChanged()
        {
            if(!IsEditing)return;
            if(editingId!=owner.SelectedId)
            {
                if(dragging)CancelDrag();
                editingId=owner.SelectedId;
                index=-1;
                if(selectingPath)pickedPathId=editingId;
            }
            Refresh();
        }
        public void End(){CancelWidthAdjustment();if(dragging)CancelDrag();CloseHouseMenu();IsEditing=false;editingId=null;if(panel)panel.SetActive(false);if(owner&&owner.hierarchyToggle)owner.hierarchyToggle.interactable=true;}
        public void RefreshEndpointActions()
        {
            if(!IsEditing)return;
            owner.selectionActions.SetActive(false);
            view.Present(selectingPath, addingPoints, placingEndpoint,
                Current != null && !Current.IsRailing && !owner.Anchors.IsFlagstone(Current) && !addingPoints && !placingEndpoint && !selectingPath && EndpointSelected && !BoundPoint);
            if(addingPoints||!EndpointSelected||BoundPoint)CloseHouseMenu();
            owner.RefreshPathShortcuts(this);
        }
        public void ToggleHouseMenu()
        {
            if(!EndpointSelected||BoundPoint)return;
            if(owner.inventoryPanel.activeSelf){CloseHouseMenu();owner.RefreshPathShortcuts(this);return;}
            var handler=owner.GetComponent<HouseBuildingHandler>();if(!handler)return;
            owner.hierarchyPanel.SetActive(false);owner.inventoryPanel.SetActive(true);houseMenuOpen=true;
            owner.ShowInventoryChoices(handler.CanAttachToBoardwalk,definition=>CreateHouse((HouseDefinition)definition));
            owner.RefreshPathShortcuts(this);
        }
        void CloseHouseMenu()
        {
            if(!houseMenuOpen)return;houseMenuOpen=false;
            if(owner){owner.inventoryPanel.SetActive(false);owner.BuildInventoryMenu();}
        }

        readonly Dictionary<string, (string path, string point)> houseEndpoints = new();
        internal void ClearHouseEndpoints() => houseEndpoints.Clear();

        internal (string path, string point) LinkedEndpoint(string houseId)
        {
            var doc = owner.Session.Document;
            houseEndpoints.TryGetValue(houseId, out var preferred);
            (string path, string point) first = default;
            foreach (var path in doc.nodes.OfType<BoardwalkNode>())
            {
                for (int i = 0; i < path.points.Count; i += Mathf.Max(1, path.points.Count - 1))
                {
                    var point = path.points[i];
                    if (point.target?.anchor != "socket" || !doc.IsInside(point.target.targetId, houseId)) continue;
                    var endpoint = (path.id, point.id);
                    if (endpoint == preferred) return endpoint;
                    if (first.path == null) first = endpoint;
                }
            }
            return first;
        }

        internal void SelectEndpoint(string pathId, string pointId)
        {
            owner.SelectNode(pathId);
            if (!IsEditing) owner.GetComponent<BoardwalkBuildingHandler>().ResumePointEditing();
            if (!IsEditing || Current == null) return;
            index = Current.points.FindIndex(point => point.id == pointId);
            addingPoints = selectingPath = placingEndpoint = false;
            pickedPathId = null;
            openedFrame = Time.frameCount;
            Refresh();
        }

        void CreateHouse(HouseDefinition definition)
        {
            try
            {
                if (!EndpointSelected || BoundPoint) return;
                var pathId = editingId;
                var pointId = Current.points[index].id;
                var id = owner.GetComponent<HouseBuildingHandler>().AttachHouseToBoardwalk(definition, pathId, index);
                houseEndpoints[id] = (pathId, pointId);
                CloseHouseMenu();End();owner.SelectNode(id);owner.status.text="房屋已连接到栈道。";
            }
            catch(Exception error){owner.status.text=error.Message;}
        }
        void Run(Action action){try{action();Refresh();owner.status.text="路径已更新。";}catch(Exception e){owner.RestorePreview();Refresh();owner.status.text=e.Message;}}
        void BeginWidthAdjustment()
        {
            if (!HasSelectedPath || dragging) return;
            adjustingWidth = true;
            widthChanged = false;
            pendingWidth = width.value;
        }

        bool configuringSlider;
        void ChangeWidth(float value)
        {
            if (!HasSelectedPath || dragging) return;
            if (configuringSlider) return;
            pendingWidth = Mathf.Clamp(Mathf.Round(value * 10f) * .1f, width.minValue, width.maxValue);
            width.SetValueWithoutNotify(pendingWidth);
            if (!adjustingWidth)
            {
                CommitWidth();
                return;
            }

            var preview = owner.Session.Document.Copy();
            ((BoardwalkNode)preview.Require(pickedPathId)).PathAdjustment = pendingWidth;
            RefitDeckRails(preview,pickedPathId);
            widthChanged = true;
            previewDocument = preview;
            owner.PreviewDocument(preview);
            ShowWidth(pendingWidth);
        }

        void EndWidthAdjustment()
        {
            if (!adjustingWidth) return;
            adjustingWidth = false;
            previewDocument = null;
            if (widthChanged) CommitWidth();
        }

        void CancelWidthAdjustment()
        {
            if (!adjustingWidth) return;
            adjustingWidth = false;
            previewDocument = null;
            owner.RestorePreview();
            Refresh();
        }

        void CommitWidth()
        {
            string id = pickedPathId;
            if (!HasSelectedPath || !(owner.Session.Document.Find(id) is BoardwalkNode path)) return;
            if (Mathf.Approximately(path.PathAdjustment, pendingWidth))
            {
                owner.RestorePreview();
                Refresh();
                return;
            }
            Run(() => owner.Session.Execute("调整栈道宽度", doc => { ((BoardwalkNode)doc.Require(id)).PathAdjustment = pendingWidth; RefitDeckRails(doc,id); }));
        }

        void SelectPathMode()
        {
            if (!IsEditing || placingEndpoint || selectingPath) return;
            if (dragging) CancelDrag();
            addingPoints = false;
            selectingPath = true;
            pickedPathId = editingId;
            index = -1;
            CloseHouseMenu();
            Refresh();
            owner.status.text = "已选中整段路径。";
        }

        void PickPath(Ray ray)
        {
            pickedPathId = null;
            if (Physics.Raycast(ray, out var hit, 2000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<BoardwalkViewCurrent>())
            {
                // Removing a junction can leave several independent paths. Selection follows the hit view.
                var view = hit.collider.GetComponentInParent<NodeView>();
                if (view && owner.Session.Document.Find(view.Id) is BoardwalkNode path)
                {
                    owner.SelectNode(path.id);
                    pickedPathId = path.id;
                }
            }
            Refresh();
        }

        void DeleteSelectedPath()
        {
            if (!CanUsePathActions) return;
            var path = Current;
            string host = (path.curve as OffsetBezierPath)?.edgeHostId;
            try
            {
                owner.Layout.Remove(path.id);
                if (owner.Session.Document.Find(host) != null) owner.SelectNode(host);
                owner.status.text = path.IsRailing ? "已拆除这段栏杆 · 可撤销" : "已拆除这段路径 · 可撤销";
            }
            catch (Exception error) { owner.status.text = error.Message; }
        }

        void ShowWidth(float value) => widthValue.text = value.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        void SetAddPoints(bool enabled)
        {
            if (!IsEditing || placingEndpoint) return;
            if (dragging) CancelDrag();
            CancelWidthAdjustment();
            selectingPath = false;
            pickedPathId = null;
            addingPoints = enabled;
            Refresh();
            owner.status.text = enabled
                ? "按住桥面添加并拖动控制点，松手确认。"
                : "点击控制点编辑，或在栈道边缘新增分支。";
        }

        void BeginInsertDrag(Ray ray, Vector2 pointer)
        {
            RefreshConnectedPaths();
            BoardwalkNode path = null;
            PathAnchorResolver.Anchor at = default;
            Vector3 insertPosition = default;
            float radius = 8f;
            foreach (var candidate in connectedPaths)
            {
                if (!candidate.IsRailing || !owner.TryGetNodeObject(candidate.id, out var root)) continue;
                var railing = root.GetComponentInChildren<BoardwalkViewCurrent>();
                if (!railing || !railing.TryPickRailingForInsert(owner.sceneCamera, pointer, radius, out float t, out float pixels)) continue;
                radius = pixels;
                path = candidate;
                var points = owner.Anchors.LocalPoints(path);
                float scaled = t * (points.Count - 1);
                int span = Mathf.Min(Mathf.FloorToInt(scaled), points.Count - 2);
                at.startId = path.points[span].id;
                at.t = scaled - span;
                // Store a point on the source curve so the lateral offset is applied exactly once.
                insertPosition = root.transform.TransformPoint(PathAnchorResolver.EvaluatePoints(points, t));
            }
            if (path == null)
            {
                if (!Physics.Raycast(ray, out var hit, 2000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < .5f || !hit.collider.GetComponent<BoardwalkViewCurrent>()) return;
                var view = hit.collider.GetComponentInParent<NodeView>();
                path = view ? connectedPaths.Find(candidate => candidate.id == view.Id) : null;
                if (path == null || path.IsRailing || !owner.Anchors.TryPickEdge(path, owner.sceneCamera, pointer, 2000f, out at, centerline: true)) return;
                insertPosition = new Vector3(hit.point.x, at.position.y, hit.point.z);
            }
            if (path.points.Count >= 24) { owner.status.text = "最多 24 个节点。"; return; }
            int segment = path.points.FindIndex(point => point.id == at.startId);
            if (segment < 0 || at.t < .001f || at.t > .999f) return;
            if (path.id != editingId)
            {
                owner.SelectNode(path.id);
                if (path.id != editingId) return;
            }

            start = preview = insertPosition;
            plane = new Plane(Vector3.up, start);
            if (!plane.Raycast(ray, out float distance)) return;
            hitStart = ray.GetPoint(distance);
            insertedPoint = BoardwalkPointData.Free(owner.SelectedObject.InverseTransformPoint(start));
            insertionSegment = segment;
            insertionParameter = at.t;
            previewDocument = null;
            pendingAnchor = null;
            moved = false;
            dragging = true;
            Refresh();
        }

        static void InsertPoint(BuildingDocument document, string id, int segment, float t, BoardwalkPointData inserted)
        {
            var points = ((BoardwalkNode)document.Require(id)).points;
            if (points.Count >= 24) throw new InvalidOperationException("最多 24 个节点。");
            if (segment + 1 < points.Count)
            {
                string first = points[segment].id, last = points[segment + 1].id;
                foreach (var child in document.nodes.OfType<BoardwalkNode>())
                foreach (var point in child.points)
                {
                    var target = point.target;
                    if (target == null || target.anchor != "edge" || target.targetId != id ||
                        target.pointId != first || target.endPointId != last) continue;
                    if (target.t <= t) { target.endPointId = inserted.id; target.t /= t; }
                    else { target.pointId = inserted.id; target.t = (target.t - t) / (1f - t); }
                }
            }
            points.Insert(segment + 1, inserted.Copy());
        }

        void Remove()
        {
            if (index < 0 || Current == null || Current.points.Count <= 2) return;
            int removedIndex = index;
            owner.Session.Execute("删除栈道节点", doc =>
            {
                var path = (BoardwalkNode)doc.Require(editingId);
                var points = path.points;
                string removed = points[removedIndex].id;
                bool merge = removedIndex > 0 && removedIndex + 1 < points.Count;
                var resolver = owner.CreateAnchorResolver(doc);
                var local = resolver.LocalPoints(path);
                float split = .5f;
                if (merge)
                {
                    float left = Vector3.Distance(local[removedIndex-1], local[removedIndex]);
                    float right = Vector3.Distance(local[removedIndex], local[removedIndex+1]);
                    if (left + right > .0001f) split = left / (left + right);
                }
                var detachments = new List<(BoardwalkPointData point, Vector3 position)>();
                var mergedEdges = new List<PathAnchorReference>();
                foreach (var branch in doc.nodes.OfType<BoardwalkNode>())
                {
                    List<Vector3> positions = null;
                    for (int i = 0; i < branch.points.Count; i++)
                    {
                        var point = branch.points[i];
                        var target = point.target;
                        if (target == null || target.targetId != path.id ||
                            (target.pointId != removed && target.endPointId != removed)) continue;
                        if (merge && target.anchor == "edge") mergedEdges.Add(target);
                        else
                        {
                            positions ??= resolver.LocalPoints(branch);
                            detachments.Add((point, positions[i]));
                        }
                    }
                }
                foreach (var target in mergedEdges)
                {
                    target.t = target.pointId == removed ? Mathf.Lerp(split, 1f, target.t) : target.t * split;
                    target.pointId = points[removedIndex-1].id;
                    target.endPointId = points[removedIndex+1].id;
                }
                foreach (var entry in detachments)
                {
                    entry.point.position = entry.position;
                    entry.point.target = null;
                }
                points.RemoveAt(removedIndex);
                RefitDeckRails(doc,editingId);
            });
            index = Mathf.Min(removedIndex, Current.points.Count - 1);
        }
        void Detach(){if(!BoundPoint)return;string id=editingId;var local=owner.Anchors.LocalPoints(Current)[index];owner.Session.Execute("解除节点绑定",doc=>{var point=((BoardwalkNode)doc.Require(id)).points[index];point.position=local;point.target=null;RefitDeckRails(doc,id);});}
        void Refresh()
        {
            if (!IsEditing || Current == null) return;
            index = Mathf.Clamp(index, -1, Current.points.Count - 1);
            pointLabel.gameObject.SetActive(index >= 0);
            if (index >= 0)
                pointLabel.text = $"节点 {index + 1} / {Current.points.Count}" + (BoundPoint ? " · 已连接" : "");

            pathActions.SetActive(HasSelectedPath);
            if (HasSelectedPath && !adjustingWidth)
            {
                configuringSlider = true;
                float limit = Current.curve is OffsetBezierPath { fittedToEdge: true }
                    ? Mathf.Max(5f, Current.transform.scale * 2.5f) : 5f;
                width.maxValue = limit;
                width.minValue = Current.IsRailing ? -limit : .8f;
                width.SetValueWithoutNotify(Current.PathAdjustment);
                configuringSlider = false;
                ShowWidth(Current.PathAdjustment);
            }
            view.adjustmentCaption.text = owner.Anchors.IsFlagstone(Current) ? "石板路宽度" : Current.IsRailing ? "栏杆偏移" : "所选栈道宽度";
            width.gameObject.SetActive(true);
            widthValue.gameObject.SetActive(true);
            width.interactable = !dragging;
            selectPathTool.interactable = !placingEndpoint;
            deletePath.interactable = !adjustingWidth;
            if (addPointsTool) addPointsTool.interactable = !placingEndpoint;
            if (editPointsTool) editPointsTool.interactable = !placingEndpoint;
            remove.gameObject.SetActive(!selectingPath && index >= 0 && Current.points.Count > 2);
            detach.gameObject.SetActive(!selectingPath && BoundPoint);
            remove.interactable = detach.interactable = !dragging;
            RefreshEndpointActions();
        }
        void Update()
        {
            if(!IsEditing||Current==null||openedFrame==Time.frameCount)return;
            var mouse=Mouse.current;
            if (owner.HandbookOpen && owner.HandleHandbookEscape()) return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)
            {
                if(adjustingWidth)CancelWidthAdjustment();
                else if(dragging)CancelPointerDrag();
                else if(selectingPath && pickedPathId!=null){pickedPathId=null;Refresh();}
                else if(addingPoints||selectingPath)SetAddPoints(false);
                else if(houseMenuOpen)CloseHouseMenu();
                else owner.GetComponent<BoardwalkBuildingHandler>().PausePointEditing();
                return;
            }
            if(mouse==null||adjustingWidth)return;
            var focus=EventSystem.current?.currentSelectedGameObject;
            bool typing = focus && focus.TryGetComponent<InputField>(out var field) && field.isFocused;
            if(!dragging && !typing && Keyboard.current is Keyboard keys && owner.HandleHistoryShortcut(keys))return;
            if(!typing && CanUsePathActions && CurveScreenHandles.DeletePressed)
            {
                if(!selectingPath && index>=0)
                {
                    if(Current.points.Count>2) Run(Remove);
                    else owner.status.text = EditingRailing ? "栏杆至少需要两个节点。要拆整段，请点「拆除栏杆」。" : "路径至少需要两个节点。";
                }
                else DeleteSelectedPath();
                return;
            }
            var pointer = mouse.position.ReadValue();
            var ray = owner.sceneCamera.ScreenPointToRay(pointer);
            bool overUI = owner.PointerInsideHandbook(pointer) || (EventSystem.current && EventSystem.current.IsPointerOverGameObject());
            if (selectingPath)
            {
                if (mouse.leftButton.wasPressedThisFrame && !overUI) PickPath(ray);
                return;
            }
            hoveredPointPath = null;
            if (!dragging && !overUI)
                PickNetworkPoint(pointer);
            BoardwalkNode otherPath = null;
            if (hoveredPointPath == null && !addingPoints && !dragging && !overUI &&
                owner.Session.Document.Find(owner.PathAt(pointer)) is BoardwalkNode hitPath &&
                hitPath.id != editingId)
                otherPath = hitPath;
            if (hoveredPointPath != null || otherPath != null)
            {
                branchHoverAmount = 0f;
                insertHint = null;
            }
            else
                UpdateBranchHover(pointer, !addingPoints && !dragging && !overUI);
            if (dragging)
            {
                if (placingEndpoint || mouse.leftButton.isPressed || (insertedPoint != null && mouse.leftButton.wasReleasedThisFrame))
                {
                    if(raisingPoint)
                    {
                        var position=pointHeight.Position(start,pointer);
                        if(BoardwalkNode.WithinPathBounds(owner.SelectedObject.InverseTransformPoint(position)))
                        {
                            newPreviewInput |= position!=preview;
                            preview=position;
                            moved=(preview-start).sqrMagnitude>.0001f;
                        }
                    }
                    else UpdateEndpointPreview(ray);
                }
                bool confirm = placingEndpoint
                    ? mouse.leftButton.wasPressedThisFrame && !overUI
                    : mouse.leftButton.wasReleasedThisFrame;
                if (confirm)
                {
                    if (placingEndpoint)
                    {
                        var first = owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[0]);
                        if (Vector3.ProjectOnPlane(preview - first, Vector3.up).sqrMagnitude < .0625f)
                        {
                            owner.status.text = "请把末端移离起点后再确认。";
                            return;
                        }
                    }
                    FinishDrag();
                }
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame || overUI) return;
            if(!addingPoints && CanRaisePoint)
            {
                var point=owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[index]);
                if(pointHeight.Begin(owner.sceneCamera,point,pointer))
                {
                    start=preview=point;
                    pendingAnchor=null;
                    previewDocument=null;
                    moved=false;
                    dragging=raisingPoint=true;
                    return;
                }
            }
            if (hoveredPointPath == null)
            {
                if (otherPath != null) { CloseHouseMenu(); owner.SelectNode(otherPath.id); }
                else if (addingPoints) BeginInsertDrag(ray, pointer);
                else if (TryPickNetworkEdge(pointer, BranchClickRange, out var source, out var edge, out _))
                    CreateBranch(source, edge);
                else BeginInsertDrag(ray,pointer);
                return;
            }

            if (hoveredPointPath.id != editingId)
            {
                CloseHouseMenu();
                owner.SelectNode(hoveredPointPath.id);
                if (editingId != hoveredPointPath.id) return;
            }
            index = hoveredPointIndex;
            Refresh();
            if (BoundPoint) return;
            start = owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[index]);
            plane = new Plane(Vector3.up, hoveredPointPosition);
            if (!plane.Raycast(ray, out float hit)) return;
            hitStart = ray.GetPoint(hit);
            preview = start;
            previewDocument = null;
            moved = false;
            pendingAnchor = null;
            dragging = true;
        }
        BoardwalkDefinition placementRailing;
        int placementRevision;

        public void BeginEndpointPlacement(BoardwalkDefinition railing = null)
        {
            if (!IsEditing || Current == null || !owner.SelectedObject) return;
            placementRailing = railing;
            placementRevision = owner.Session.Revision;
            insertedPoint = null;
            index = Current.points.Count - 1;
            var points = owner.Anchors.LocalPoints(Current);
            start = preview = owner.SelectedObject.TransformPoint(points[index]);
            plane = new Plane(Vector3.up, start);
            pendingAnchor = null;
            previewDocument = null;
            moved = false;
            dragging = placingEndpoint = true;
            openedFrame = Time.frameCount;
            Refresh();
            owner.status.text = Current.IsRailing ? "点击终点放好栏杆，Esc 取消这一段。" : "移动鼠标调整栈道末端，点击确认，Esc 取消调整。";
        }

        Ray lastPreviewRay;
        int lastPreviewRevision;
        bool newPreviewInput;
        void UpdateEndpointPreview(Ray ray)
        {
            if (previewDocument != null && owner.Session.Revision == lastPreviewRevision &&
                ray.origin == lastPreviewRay.origin && ray.direction == lastPreviewRay.direction) return;
            if (!plane.Raycast(ray, out float distance)) return;
            lastPreviewRevision = owner.Session.Revision;
            lastPreviewRay = ray;
            newPreviewInput = true;
            var hit = ray.GetPoint(distance);
            var candidate = placingEndpoint ? hit : start + hit - hitStart;
            if (!BoardwalkNode.WithinPathBounds(owner.SelectedObject.InverseTransformPoint(candidate))) return;
            preview = candidate;
            // During first placement the cursor targets the visible slope, not the horizontal drag plane.
            if (owner.Anchors.FollowsSurface(Current) && placingEndpoint && Physics.Raycast(ray, out var surfaceHit, 2000f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                IslandController.Instance?.world?.EnvironmentTransform is Transform environment &&
                surfaceHit.transform.IsChildOf(environment) && surfaceHit.normal.y > .2f)
                preview = surfaceHit.point;
            pendingAnchor = null;
            if (insertedPoint != null) { preview = owner.Anchors.PlaceOnIsland(Current, preview); return; }
            if (owner.TryFindAnchor(preview, editingId, out var target, out var snapped))
            {
                pendingAnchor = target;
                preview = snapped;
            }
            else preview = owner.AlignOnGround(preview, editingId, false,
                owner.Anchors.LocalPoints(Current).Where((_, i) => i != index).Select(owner.SelectedObject.TransformPoint));
            if (pendingAnchor == null) preview = owner.Anchors.PlaceOnIsland(Current, preview);
            moved = (preview - start).sqrMagnitude > .0001f || pendingAnchor != null;
        }

        string branchAwaitingCut;

        void CreateBranch(BoardwalkNode source, PathAnchorResolver.Anchor anchor)
        {
            try
            {
                var id = PlaceBranch(source,anchor,out var railing);
                owner.SelectNode(id);SelectionChanged();BeginEndpointPlacement(railing);
                if (!source.IsRailing) branchAwaitingCut = id;
            }
            catch(Exception e){owner.status.text=e.Message;}
        }
        string PlaceBranch(BoardwalkNode source, PathAnchorResolver.Anchor anchor, out BoardwalkDefinition railing)
        {
            // The combination leaves an open deck and separate, fitted railings in the document.
            // Inspect the two sides so this also works on a previously placed combination.
            BoardwalkDefinition branchRailing = null;
            if (!source.IsRailing)
            {
                var rails = owner.Session.Document.nodes.OfType<BoardwalkNode>()
                    .Where(n => n.curve is OffsetBezierPath fit && fit.edgeHostId == source.id).ToList();
                if (rails.Any(n => ((OffsetBezierPath)n.curve).RibbonSide == -1) &&
                    rails.Any(n => ((OffsetBezierPath)n.curve).RibbonSide == 1))
                    branchRailing = (BoardwalkDefinition)owner.FindDefinition(rails[0].definitionId);
            }
            railing = branchRailing;
            string parent = source.id, id = Guid.NewGuid().ToString("N");
            float yaw = Mathf.Atan2(anchor.direction.x, anchor.direction.z) * Mathf.Rad2Deg;
            float parentScale = source.transform.scale;
            float verticalOffset = source.curve.BranchBaseOffset(parentScale, BoardwalkViewCurrent.DeckHeight);
            var position = anchor.position + Vector3.up * verticalOffset;
            var connection = new PathAnchorReference
            {
                targetId = parent, anchor = "edge", pointId = anchor.startId,
                endPointId = anchor.endId, t = anchor.t, side = anchor.side,
                offset = Vector3.up * (verticalOffset / parentScale)
            };
            var branch = new BoardwalkNode
            {
                id = id, parentId = source.parentId, name = source.IsRailing ? "栏杆分支" : "栈道分支",
                definitionId = source.definitionId, curve = source.curve.CreateBranch(parentScale),
                transform = new NodeTransform { position = position, yaw = yaw },
                points = new System.Collections.Generic.List<BoardwalkPointData>
                {
                    new BoardwalkPointData { target = connection },
                    BoardwalkPointData.Free(Vector3.forward * 6)
                }
            };
            owner.Session.Execute("创建栈道分支", doc =>
            {
                doc.nodes.Add(branch);
                if (branchRailing) owner.PlaceDeckRailings(doc,branch,branchRailing);
            });
            return id;
        }
        void FinishInsert()
        {
            var point = insertedPoint;
            point.position = owner.SelectedObject.InverseTransformPoint(preview);
            insertedPoint = null;
            dragging = false;
            previewDocument = null;
            Run(() =>
            {
                owner.Session.Execute("插入栈道节点", doc => { InsertPoint(doc, editingId, insertionSegment, insertionParameter, point); RefitDeckRails(doc,editingId); });
                index = insertionSegment + 1;
            });
        }

        List<BoardwalkNode> RefitDeckRails(BuildingDocument doc,string edgeHostId)
        {
            if (doc.Find(edgeHostId) is not BoardwalkNode deck || deck.IsRailing) return new List<BoardwalkNode>();
            var decks = new HashSet<string> { edgeHostId };
            var paths = doc.nodes.OfType<BoardwalkNode>().ToList();
            // Connected decks can move with their anchor, or acquire a different entrance width.
            var queue = new Queue<BoardwalkNode>();
            queue.Enqueue(deck);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var path in paths)
                {
                    if (path.IsRailing || decks.Contains(path.id)) continue;
                    if (!path.points.Any(p => p.target?.targetId == current.id) &&
                        !current.points.Any(p => p.target?.targetId == path.id)) continue;
                    decks.Add(path.id);
                    queue.Enqueue(path);
                }
            }
            return owner.RefitEdgeAttachments(doc,decks);
        }

        // Resolve the same endpoint, including an unusable snap target, for preview and commit.
        void ApplyEndpoint(BuildingDocument doc, Vector3 local, PathAnchorReference target)
        {
            if (target != null)
            {
                var trial = doc.Copy();
                try
                {
                    BoardwalkAnchorGrowth.MovePoint(trial, editingId, index, local, target, owner.CreateAnchorResolver);
                    AnchorReferenceValidation.Validate(trial);
                }
                catch (InvalidOperationException) { target = null; }
            }
            BoardwalkAnchorGrowth.MovePoint(doc, editingId, index, local, target, owner.CreateAnchorResolver);
        }
        void FinishDrag()
        {
            raisingPoint=false;
            if (insertedPoint != null) { FinishInsert(); return; }
            bool newPath = placingEndpoint;
            bool newRail = newPath && Current.IsRailing;
            placingEndpoint = dragging = false;
            previewDocument = null;
            var cut = branchAwaitingCut;
            branchAwaitingCut = null;
            var railing = placementRailing;
            placementRailing = null;
            if (!moved && cut == null) { owner.RestorePreview(); Refresh(); return; }
            var local = owner.SelectedObject.InverseTransformPoint(preview);
            var target = pendingAnchor;
            pendingAnchor = null;
            void Apply(BuildingDocument doc)
            {
                if (moved) ApplyEndpoint(doc,local,target);
                if (cut != null) BoardwalkRailingCut.OpenEntrance(doc, (BoardwalkNode)doc.Require(cut), owner.CreateAnchorResolver(doc));
                RefitDeckRails(doc,editingId);
            }
            Run(() =>
            {
                if (newRail || railing) owner.Session.ExecuteAutomatic(newRail ? "放置栏杆" : "放置带栏杆栈道",Apply,placementRevision);
                else owner.Session.Execute("更新栈道路径",Apply);
                if (newPath) index = -1;
            });
        }

        void LateUpdate()
        {
            if(!dragging||!IsEditing||Current==null||!owner.SelectedObject)return;
            if (previewDocument != null && !newPreviewInput) return;
            newPreviewInput = false;
            RefreshConnectedPaths();
            var document=owner.Session.Document.Copy();
            if (insertedPoint != null)
            {
                var point = insertedPoint.Copy();
                point.position = owner.SelectedObject.InverseTransformPoint(preview);
                InsertPoint(document, editingId, insertionSegment, insertionParameter, point);
                previewDocument = document;
                owner.PreviewBoardwalks(document,connectedPaths.Concat(RefitDeckRails(document,editingId)).Distinct());
                return;
            }
            ApplyEndpoint(document,owner.SelectedObject.InverseTransformPoint(preview),pendingAnchor);
            previewDocument=document;
            var paths = connectedPaths.Concat(RefitDeckRails(document,editingId)).Distinct();
            owner.PreviewBoardwalks(document,paths);
        }
        void CancelPointerDrag()
        {
            bool discard = placingEndpoint && Current.IsRailing && placementRevision == owner.Session.Revision;
            var source = discard ? Current.points[0].target?.targetId : null;
            CancelDrag();
            if (!discard) return;
            owner.Session.Undo();
            if (owner.Session.Document.Find(source) is BoardwalkNode) owner.SelectNode(source);
            owner.status.text="已取消这段栏杆。";
        }

        void CancelDrag(){
            raisingPoint=false;
            placementRailing = null;
            var cut = branchAwaitingCut;
            branchAwaitingCut = null;
            if (cut != null && owner.Session?.Document.Find(cut) is BoardwalkNode)
                owner.Session.Execute("打开栈道分支入口", doc => BoardwalkRailingCut.OpenEntrance(doc, (BoardwalkNode)doc.Require(cut), owner.CreateAnchorResolver(doc)));
            insertedPoint=null;placingEndpoint=false;dragging=false;previewDocument=null;owner.RestorePreview();Refresh();}
        void RefreshConnectedPaths()
        {
            var document = owner.Session.Document;
            if (networkDocument == document && networkSelection == editingId) return;
            networkDocument = document;
            networkSelection = editingId;
            connectedPaths.Clear();

            var paths = document.nodes.OfType<BoardwalkNode>().ToDictionary(path => path.id);
            var links = new Dictionary<string, List<string>>();
            foreach (var path in paths.Values) links.Add(path.id, new List<string>());
            foreach (var path in paths.Values)
            foreach (var point in path.points)
            {
                var target = point.target;
                if (target == null || (target.anchor != "edge" && target.anchor != "point") ||
                    !links.TryGetValue(target.targetId, out var neighbors)) continue;
                links[path.id].Add(target.targetId);
                neighbors.Add(path.id);
            }

            var pending = new Queue<string>();
            var visited = new HashSet<string> { editingId };
            pending.Enqueue(editingId);
            while (pending.Count > 0)
            {
                var id = pending.Dequeue();
                connectedPaths.Add(paths[id]);
                foreach (var neighbor in links[id])
                    if (visited.Add(neighbor)) pending.Enqueue(neighbor);
            }
        }

        static Vector3 HandlePosition(PathAnchorResolver resolver,BoardwalkNode node,List<Vector3> points,int i) =>
            node.curve is OffsetBezierPath { fittedToEdge:true } ? resolver.SurfacePoint(node,points,i/(float)(points.Count-1)) : points[i];
        void PickNetworkPoint(Vector2 pointer)
        {
            RefreshConnectedPaths();
            float nearest = 18f;
            foreach (var path in connectedPaths)
            {
                if (!owner.TryGetNodeObject(path.id, out var root) || !root.activeInHierarchy) continue;
                var points = owner.Anchors.LocalPoints(path);
                for (int i = 0; i < points.Count; i++)
                {
                    var position = root.transform.TransformPoint(HandlePosition(owner.Anchors,path,points,i));
                    float distance = CurveScreenHandles.Distance(owner.sceneCamera, position, pointer);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    hoveredPointPath = path;
                    hoveredPointIndex = i;
                    hoveredPointPosition = position;
                }
            }
        }

        bool TryPickNetworkEdge(Vector2 pointer, float radius, out BoardwalkNode source,
            out PathAnchorResolver.Anchor anchor, out Vector3 position)
        {
            RefreshConnectedPaths();
            source = null;
            anchor = default;
            position = default;
            foreach (var path in connectedPaths)
            {
                if (!owner.TryGetNodeObject(path.id, out var root) || !root.activeInHierarchy) continue;
                PathAnchorResolver.Anchor edge;
                Vector3 deck;
                float distance;
                if (path.curve.BranchAttachment == BranchAttachment.ExistingPost)
                {
                    var view = root.GetComponentInChildren<BoardwalkViewCurrent>();
                    if (!view || !view.TryPickPost(owner.sceneCamera, pointer, radius, out float t, out deck, out distance)) continue;
                    float scaled = t * (path.points.Count - 1);
                    int segment = Mathf.Min(Mathf.FloorToInt(scaled), path.points.Count - 2);
                    edge = owner.Anchors.At(path, segment, scaled - segment, 1);
                }
                else
                {
                    if (!owner.Anchors.TryPickEdge(path, owner.sceneCamera, pointer, radius, out edge)) continue;
                    deck = edge.position + Vector3.up * (owner.Anchors.SurfaceHeight(path) * path.transform.scale);
                    distance = CurveScreenHandles.Distance(owner.sceneCamera, deck, pointer);
                }
                if (distance >= radius) continue;
                radius = distance;
                source = path;
                anchor = edge;
                position = deck;
            }
            return source != null;
        }

        void UpdateBranchHover(Vector2 pointer, bool canPick)
        {
            if (branchHoverPathId != editingId)
            {
                branchHoverPathId = editingId;
                branchHoverAmount = 0f;
            }

            float target = 0f;
            insertHint = null;
            if (canPick && TryPickNetworkEdge(pointer, BranchHoverRange, out _, out _, out var position))
            {
                branchHoverPosition = position;
                float distance = CurveScreenHandles.Distance(owner.sceneCamera, position, pointer);
                target = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(0f, BranchHoverRange, distance));
            }

            if (canPick && target < .5f && !Current.IsRailing &&
                owner.Anchors.TryPickEdge(Current,owner.sceneCamera,pointer,12f,out var at,centerline:true))
                insertHint = at.position + Vector3.up * (owner.Anchors.SurfaceHeight(Current) * Current.transform.scale);
            branchHoverAmount = Mathf.MoveTowards(branchHoverAmount, target, Time.unscaledDeltaTime * 10f);
        }

        void ShowWorldHint(Vector3 point,string label)
        {
            var p=owner.sceneCamera.WorldToScreenPoint(point);
            if(p.z>0) GUI.Box(new Rect(p.x+16,Screen.height-p.y-13,84,26),label);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!IsEditing||Current==null||!owner.SelectedObject||!owner.sceneCamera||selectingPath)return;
            var document=(dragging||adjustingWidth)&&previewDocument!=null?previewDocument:owner.Session.Document;
            var resolver=owner.CreateAnchorResolver(document);
            if (!addingPoints && hoveredPointPath == null && branchHoverPathId == editingId && branchHoverAmount > .001f)
                CurveScreenHandles.Draw(owner.sceneCamera, branchHoverPosition,
                    new Color(.55f, 1f, .35f, branchHoverAmount),
                    Mathf.Lerp(4f, 13f, branchHoverAmount), true);
            if (!dragging && !addingPoints && hoveredPointPath == null)
            {
                if (insertHint.HasValue && branchHoverAmount < .5f)
                    CurveScreenHandles.Draw(owner.sceneCamera,insertHint.Value,new Color(1,.94f,.76f),9,true);
                else if (branchHoverAmount > .5f) ShowWorldHint(branchHoverPosition,"拉出分支");
            }
            if (dragging && pendingAnchor != null) ShowWorldHint(preview,"接到这里");
            RefreshConnectedPaths();
            foreach (var member in connectedPaths)
            {
                if (!owner.TryGetNodeObject(member.id, out var root) || !root.activeInHierarchy) continue;
                var current = document.Find(member.id) as BoardwalkNode;
                if (current == null) continue;
                var points = resolver.LocalPoints(current);
                for (int i = 0; i < points.Count; i++)
                {
                    bool active = member.id == editingId && i == (insertedPoint != null && previewDocument != null
                        ? insertionSegment + 1 : index);
                    var color = active ? new Color(1, .75f, .2f) : new Color(.3f, 1, .8f);
                    var world=root.transform.TransformPoint(HandlePosition(resolver,current,points,i));
                    CurveScreenHandles.Draw(owner.sceneCamera,world,color,active ? 10f : 8f);
                    if(active && !addingPoints && !placingEndpoint && CanRaisePoint && (!dragging || raisingPoint))
                        pointHeight.Draw(owner.sceneCamera,world,raisingPoint);
                }
            }
            if (!dragging && hoveredPointPath != null)
                CurveScreenHandles.Draw(owner.sceneCamera, hoveredPointPosition, new Color(1f, .75f, .2f), 12f);
        }
    }
}
