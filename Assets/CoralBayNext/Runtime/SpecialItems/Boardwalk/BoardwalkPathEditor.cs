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
        [System.NonSerialized] public Button close,remove,detach;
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
        [NonSerialized] BoardwalkPointData insertedPoint;
        int insertionSegment;
        float insertionParameter;

        public bool IsEditing{get;private set;}
        int openedFrame;
        const float BranchHoverRange = 42f;
        const float BranchClickRange = 16f;
        string branchHoverPathId;
        Vector3 branchHoverPosition;
        float branchHoverAmount;
        BoardwalkNode hoveredPointPath;
        int hoveredPointIndex;
        Vector3 hoveredPointPosition;
        BuildingDocument networkDocument;
        string networkSelection;
        readonly List<BoardwalkNode> connectedPaths = new List<BoardwalkNode>();
        string editingId;int index;bool dragging,moved,placingEndpoint;Plane plane;Vector3 start,hitStart,preview;[NonSerialized] PathAnchorReference pendingAnchor;
        bool houseMenuOpen;
        BuildingDocument previewDocument;
        public bool PlacingEndpoint => placingEndpoint;
        public BoardwalkEditorUI Controls => view;
        public bool EndpointSelected=>IsEditing&&Current!=null&&(index==0||index==Current.points.Count-1);
        BoardwalkNode Current=>owner.Session?.Document.Find(editingId) as BoardwalkNode;
        bool BoundPoint=>index >= 0 && Current?.points[index].target!=null;
        public void BindUI()
        {
            if (addPointsTool) addPointsTool.onClick.AddListener(() => SetAddPoints(true));
            if (editPointsTool) editPointsTool.onClick.AddListener(() => SetAddPoints(false));
            close.onClick.AddListener(owner.GetComponent<BoardwalkBuildingHandler>().PausePointEditing);
            selectPathTool.onClick.AddListener(SelectPathMode);
            deletePath.onClick.AddListener(DeleteSelectedPath);
            width.BeginAdjustment += BeginWidthAdjustment;
            width.EndAdjustment += EndWidthAdjustment;
            width.onValueChanged.AddListener(ChangeWidth);
            remove.onClick.AddListener(() => Run(Remove));
            detach.onClick.AddListener(() => Run(Detach));
            panel.SetActive(false);
        }
        public void Begin(){if(!(owner.Session?.Document.Find(owner.SelectedId) is BoardwalkNode n))return;addingPoints=selectingPath=false;pickedPathId=null;editingId=n.id;insertedPoint=null;placingEndpoint=dragging=false;index=n.points.Count-1;IsEditing=true;openedFrame=Time.frameCount;panel.SetActive(true);Refresh();}
        public void SelectionChanged(){if(!IsEditing||editingId==owner.SelectedId)return;if(dragging)CancelDrag();editingId=owner.SelectedId;index=Current!=null?Current.points.Count-1:-1;Refresh();}
        public void End(){CancelWidthAdjustment();if(dragging)CancelDrag();CloseHouseMenu();IsEditing=false;editingId=null;if(panel)panel.SetActive(false);if(owner&&owner.hierarchyToggle)owner.hierarchyToggle.interactable=true;}
        public void RefreshEndpointActions()
        {
            if(!IsEditing)return;
            owner.selectionActions.SetActive(false);
            view.Present(selectingPath, addingPoints, placingEndpoint,
                !addingPoints && !placingEndpoint && !selectingPath && EndpointSelected && !BoundPoint);
            if(addingPoints||!EndpointSelected||BoundPoint)CloseHouseMenu();
        }
        public void ToggleHouseMenu()
        {
            if(!EndpointSelected||BoundPoint)return;
            if(owner.inventoryPanel.activeSelf){CloseHouseMenu();return;}
            var handler=owner.GetComponent<HouseBuildingHandler>();if(!handler)return;
            owner.hierarchyPanel.SetActive(false);owner.inventoryPanel.SetActive(true);houseMenuOpen=true;
            owner.ShowInventoryChoices(handler.CanAttachToBoardwalk,definition=>CreateHouse((HouseDefinition)definition));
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
                CloseHouseMenu();End();owner.SelectNode(id);owner.status.text="房屋已连接到栈道，请保存布局。";
            }
            catch(Exception error){owner.status.text=error.Message;}
        }
        void Run(Action action){try{action();Refresh();owner.status.text="栈道路径已更新，请保存布局。";}catch(Exception e){owner.RestorePreview();Refresh();owner.status.text=e.Message;}}
        void BeginWidthAdjustment()
        {
            if (!HasSelectedPath || dragging) return;
            adjustingWidth = true;
            widthChanged = false;
            pendingWidth = width.value;
        }

        void ChangeWidth(float value)
        {
            if (!HasSelectedPath || dragging) return;
            pendingWidth = Mathf.Clamp(Mathf.Round(value * 10f) * .1f, width.minValue, width.maxValue);
            width.SetValueWithoutNotify(pendingWidth);
            if (!adjustingWidth)
            {
                CommitWidth();
                return;
            }

            var preview = owner.Session.Document.Copy();
            ((BoardwalkNode)preview.Require(pickedPathId)).width = pendingWidth;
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
            if (Mathf.Approximately(path.width, pendingWidth))
            {
                owner.RestorePreview();
                Refresh();
                return;
            }
            Run(() => owner.Session.Execute("调整栈道宽度", doc => ((BoardwalkNode)doc.Require(id)).width = pendingWidth));
        }

        void SelectPathMode()
        {
            if (!IsEditing || placingEndpoint || selectingPath) return;
            if (dragging) CancelDrag();
            addingPoints = false;
            selectingPath = true;
            pickedPathId = null;
            index = -1;
            CloseHouseMenu();
            Refresh();
            owner.status.text = "点击一段栈道调整宽度或删除。";
        }

        void PickPath(Ray ray)
        {
            RefreshConnectedPaths();
            pickedPathId = null;
            if (Physics.Raycast(ray, out var hit, 2000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponent<BoardwalkViewCurrent>())
            {
                var view = hit.collider.GetComponentInParent<NodeView>();
                var path = view ? connectedPaths.Find(candidate => candidate.id == view.Id) : null;
                if (path != null)
                {
                    owner.SelectNode(path.id);
                    pickedPathId = path.id;
                }
            }
            Refresh();
        }

        void DeleteSelectedPath()
        {
            if (!HasSelectedPath || adjustingWidth) return;
            var id = pickedPathId;
            RefreshConnectedPaths();
            var next = connectedPaths.FirstOrDefault(path => path.id != id)?.id;
            try
            {
                owner.Layout.Remove(id);
                if (next != null)
                {
                    owner.SelectNode(next);
                    SelectPathMode();
                }
                owner.status.text = "已删除所选栈道，可以撤销。";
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
            if (!Physics.Raycast(ray, out var hit, 2000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < .5f || !hit.collider.GetComponent<BoardwalkViewCurrent>()) return;
            var view = hit.collider.GetComponentInParent<NodeView>();
            var path = view ? connectedPaths.Find(candidate => candidate.id == view.Id) : null;
            if (path == null || !owner.Anchors.TryPickEdge(path, owner.sceneCamera, pointer, 2000f, out var at, centerline: true)) return;
            if (path.points.Count >= 24) { owner.status.text = "最多 24 个节点。"; return; }
            int segment = path.points.FindIndex(point => point.id == at.startId);
            if (segment < 0 || at.t < .001f || at.t > .999f) return;
            if (path.id != editingId)
            {
                owner.SelectNode(path.id);
                if (path.id != editingId) return;
            }

            start = preview = new Vector3(hit.point.x, at.position.y, hit.point.z);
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

        void Remove(){if(BoundPoint)throw new InvalidOperationException("不能删除分支连接点。");var id=editingId;owner.Session.Execute("删除栈道节点",doc=>{var p=((BoardwalkNode)doc.Require(id)).points;if(p.Count<=2)throw new InvalidOperationException("至少保留两个节点。");p.RemoveAt(index);});index=Mathf.Min(index,Current.points.Count-1);}
        void Detach(){if(!BoundPoint)return;string id=editingId;var local=owner.Anchors.LocalPoints(Current)[index];owner.Session.Execute("解除节点绑定",doc=>{var point=((BoardwalkNode)doc.Require(id)).points[index];point.position=local;point.target=null;});}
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
                width.SetValueWithoutNotify(Current.width);
                ShowWidth(Current.width);
            }
            width.interactable = !dragging;
            selectPathTool.interactable = !placingEndpoint;
            deletePath.interactable = !adjustingWidth;
            if (addPointsTool) addPointsTool.interactable = !placingEndpoint;
            if (editPointsTool) editPointsTool.interactable = !placingEndpoint;
            remove.gameObject.SetActive(!selectingPath && index >= 0 && !BoundPoint && Current.points.Count > 2);
            detach.gameObject.SetActive(!selectingPath && BoundPoint);
            remove.interactable = detach.interactable = !dragging;
            RefreshEndpointActions();
        }
        void Update()
        {
            if(!IsEditing||Current==null||openedFrame==Time.frameCount)return;var mouse=Mouse.current;if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){if(adjustingWidth)CancelWidthAdjustment();else if(dragging)CancelDrag();else if(selectingPath && pickedPathId!=null){pickedPathId=null;Refresh();}else if(addingPoints||selectingPath)SetAddPoints(false);else if(houseMenuOpen)CloseHouseMenu();else owner.GetComponent<BoardwalkBuildingHandler>().PausePointEditing();return;}if(mouse==null||adjustingWidth)return;
            var pointer = mouse.position.ReadValue();
            var ray = owner.sceneCamera.ScreenPointToRay(pointer);
            bool overUI = EventSystem.current && EventSystem.current.IsPointerOverGameObject();
            if (selectingPath)
            {
                if (mouse.leftButton.wasPressedThisFrame && !overUI) PickPath(ray);
                return;
            }
            hoveredPointPath = null;
            if (!dragging && !overUI)
                PickNetworkPoint(pointer);
            if (hoveredPointPath != null)
                branchHoverAmount = 0f;
            else
                UpdateBranchHover(pointer, !addingPoints && !dragging && !overUI);
            if (dragging)
            {
                if (placingEndpoint || mouse.leftButton.isPressed || (insertedPoint != null && mouse.leftButton.wasReleasedThisFrame))
                    UpdateEndpointPreview(ray);
                bool confirm = placingEndpoint
                    ? mouse.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject())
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
            if (hoveredPointPath == null)
            {
                if (addingPoints) BeginInsertDrag(ray, pointer);
                else if (TryPickNetworkEdge(pointer, BranchClickRange, out var source, out var edge, out _))
                    CreateBranch(source, edge);
                return;
            }

            if (addingPoints && hoveredPointIndex != 0 && hoveredPointIndex != hoveredPointPath.points.Count - 1) return;
            if (hoveredPointPath.id != editingId)
            {
                CloseHouseMenu();
                owner.SelectNode(hoveredPointPath.id);
                if (editingId != hoveredPointPath.id) return;
            }
            index = hoveredPointIndex;
            Refresh();
            if (BoundPoint) return;
            start = hoveredPointPosition;
            plane = new Plane(Vector3.up, start);
            if (!plane.Raycast(ray, out float hit)) return;
            hitStart = ray.GetPoint(hit);
            preview = start;
            previewDocument = null;
            moved = false;
            pendingAnchor = null;
            dragging = true;
        }
        public void BeginEndpointPlacement()
        {
            if (!IsEditing || Current == null || !owner.SelectedObject) return;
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
            owner.status.text = "移动鼠标调整栈道末端，点击确认，Esc 取消调整。";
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
            preview = placingEndpoint ? hit : start + hit - hitStart;
            pendingAnchor = null;
            if (insertedPoint != null) return;
            if (owner.TryFindAnchor(preview, editingId, out var target, out var snapped))
            {
                pendingAnchor = target;
                preview = snapped;
            }
            else preview = owner.AlignOnGround(preview, editingId, false,
                owner.Anchors.LocalPoints(Current).Where((_, i) => i != index).Select(owner.SelectedObject.TransformPoint));
            moved = (preview - start).sqrMagnitude > .0001f || pendingAnchor != null;
        }

        void CreateBranch(BoardwalkNode source, PathAnchorResolver.Anchor anchor)
        {
            try
            {
                string parent = source.id, id = Guid.NewGuid().ToString("N");
                float yaw = Mathf.Atan2(anchor.direction.x, anchor.direction.z) * Mathf.Rad2Deg;
                float parentScale = source.transform.scale;
                const float deckDrop = .02f;
                float verticalOffset = BoardwalkViewCurrent.DeckHeight * (parentScale - 1f) - deckDrop;
                var position = anchor.position + Vector3.up * verticalOffset;
                var connection = new PathAnchorReference
                {
                    targetId = parent, anchor = "edge", pointId = anchor.startId,
                    endPointId = anchor.endId, t = anchor.t, side = anchor.side,
                    offset = Vector3.up * (verticalOffset / parentScale)
                };
                owner.Session.Execute("创建栈道分支", doc => doc.nodes.Add(new BoardwalkNode
                {
                    id = id, parentId = source.parentId, name = "栈道分支",
                    definitionId = source.definitionId, width = source.width * parentScale,
                    transform = new NodeTransform { position = position, yaw = yaw },
                    points = new System.Collections.Generic.List<BoardwalkPointData>
                    {
                        new BoardwalkPointData { target = connection },
                        BoardwalkPointData.Free(Vector3.forward * 6)
                    }
                }));
                owner.SelectNode(id);SelectionChanged();BeginEndpointPlacement();
            }
            catch(Exception e){owner.status.text=e.Message;}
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
                owner.Session.Execute("插入栈道节点", doc => InsertPoint(doc, editingId, insertionSegment, insertionParameter, point));
                index = insertionSegment + 1;
            });
        }

        void FinishDrag(){if(insertedPoint!=null){FinishInsert();return;}placingEndpoint=false;dragging=false;previewDocument=null;if(!moved){owner.RestorePreview();Refresh();return;}var local=owner.SelectedObject.InverseTransformPoint(preview);var target=pendingAnchor;pendingAnchor=null;Run(()=>owner.Session.Execute("拖动栈道节点",doc=>{BoardwalkAnchorGrowth.MovePoint(doc,editingId,index,local,target,owner.CreateAnchorResolver);}));}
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
                owner.PreviewBoardwalks(document,connectedPaths);
                return;
            }
            try{BoardwalkAnchorGrowth.MovePoint(document,editingId,index,owner.SelectedObject.InverseTransformPoint(preview),pendingAnchor,owner.CreateAnchorResolver);
            AnchorReferenceValidation.Validate(document);}catch(InvalidOperationException){pendingAnchor=null;document=owner.Session.Document.Copy();BoardwalkAnchorGrowth.MovePoint(document,editingId,index,owner.SelectedObject.InverseTransformPoint(preview),null,owner.CreateAnchorResolver);}
            previewDocument=document;owner.PreviewBoardwalks(document,connectedPaths);
        }
        void CancelDrag(){insertedPoint=null;placingEndpoint=false;dragging=false;previewDocument=null;owner.RestorePreview();Refresh();}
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
                    var position = root.transform.TransformPoint(points[i]);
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
                if (!owner.Anchors.TryPickEdge(path, owner.sceneCamera, pointer, radius, out var edge)) continue;
                var deck = edge.position + Vector3.up * (BoardwalkViewCurrent.DeckHeight * path.transform.scale);
                float distance = CurveScreenHandles.Distance(owner.sceneCamera, deck, pointer);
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
            if (canPick && TryPickNetworkEdge(pointer, BranchHoverRange, out _, out _, out var position))
            {
                branchHoverPosition = position;
                float distance = CurveScreenHandles.Distance(owner.sceneCamera, position, pointer);
                target = 1f - Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(0f, BranchHoverRange, distance));
            }

            branchHoverAmount = Mathf.MoveTowards(branchHoverAmount, target, Time.unscaledDeltaTime * 10f);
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
                    CurveScreenHandles.Draw(owner.sceneCamera, root.transform.TransformPoint(points[i]), color, active ? 10f : 8f);
                }
            }
            if (!dragging && hoveredPointPath != null && (!addingPoints || hoveredPointIndex == 0 || hoveredPointIndex == hoveredPointPath.points.Count - 1))
                CurveScreenHandles.Draw(owner.sceneCamera, hoveredPointPosition, new Color(1f, .75f, .2f), 12f);
        }
    }
}
