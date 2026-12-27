using UnityEngine.EventSystems;
using System.Linq;
using System;
using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;
namespace PearlTide.Presentation
{
    public sealed class BoardwalkPathEditor : CurvePathTool
    {
        internal bool TryGetSelectedPointPivot(string selectedId,out Vector3 pivot)
        {
            pivot=default;
            if(editingId!=selectedId || selectingPath || !owner.SelectedObject)return false;
            var document=previewDocument ?? owner.Session.Document;
            if(document.Find(editingId) is not BoardwalkNode path)return false;
            int point=DisplayedIndex(path);
            if(point<0 || point>=path.points.Count)return false;
            var resolver=previewDocument==null ? owner.Anchors : owner.CreateAnchorResolver(document);
            var points=resolver.LocalPoints(path);
            pivot=owner.SelectedObject.TransformPoint(HandlePosition(resolver,path,points,point));
            return true;
        }

        internal string GuideSelectionId => selectingPath ? pickedPathId : editingId;
        [NonSerialized] BoardwalkPointData insertedPoint;
        int insertionSegment;
        float insertionParameter;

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
        bool moved;Plane plane;Vector3 start,hitStart,preview;[NonSerialized] PathAnchorReference pendingAnchor;
        CurveScreenHandles.HeightDrag pointHeight;
        bool raisingPoint, resizingPanel;
        float panelStart, panelPreview;
        Vector3 panelGrip;
        CurveScreenHandles.HeightDrag panelDrag;
        bool HasPanelHandle=>!addingPoints && (!selectingPath || HasSelectedPath) && Current!=null &&
            owner.FindDefinition(Current.definitionId) is BoardwalkDefinition { solidWoodRail:true };
        Vector3 PanelGrip(float height)
        {
            var point=owner.Anchors.SurfacePoint(Current,owner.Anchors.LocalPoints(Current),.5f);
            return owner.SelectedObject.TransformPoint(point+Vector3.up*height);
        }
        protected override bool EditHeightHandle(IslandPointer mouse,Vector2 pointer,bool overUI)
        {
            if(!resizingPanel)
            {
                if(overUI || dragging || !mouse.leftButton.wasPressedThisFrame || !HasPanelHandle)return false;
                panelStart=panelPreview=Current.panelHeight;
                panelGrip=PanelGrip(panelStart);
                if(CurveScreenHandles.ArrowDistance(owner.sceneCamera,panelGrip,Vector3.up,pointer)>12f)return false;
                panelDrag.Begin(owner.sceneCamera,panelGrip,pointer,true);
                resizingPanel=dragging=true;
                previewDocument=owner.Session.Document.Copy();
            }
            if(!mouse.leftButton.isPressed)
            {
                resizingPanel=dragging=false;
                previewDocument=null;
                if(!mouse.leftButton.wasReleasedThisFrame)owner.RestorePreview();
                else if(!Mathf.Approximately(panelStart,panelPreview))
                    Run(()=>owner.Session.Execute(GameText.Get("BoardwalkPathEditor.EditHeightHandle"),doc=>((BoardwalkNode)doc.Require(editingId)).panelHeight=panelPreview));
                return true;
            }
            float delta=panelDrag.Position(panelGrip,pointer).y-panelGrip.y;
            float height=Mathf.Clamp(panelStart+delta/owner.SelectedObject.lossyScale.y,BoardwalkNode.MinPanelHeight,BoardwalkNode.MaxPanelHeight);
            if(!Mathf.Approximately(height,panelPreview))
            {
                panelPreview=height;
                var path=(BoardwalkNode)previewDocument.Require(editingId);
                path.panelHeight=height;
                owner.PreviewBoardwalks(previewDocument,new[]{path});
            }
            return true;
        }
        void CancelPanelHeight()
        {
            resizingPanel=dragging=false;
            previewDocument=null;
            owner.RestorePreview();
        }
        bool SocketEndpoint => EndpointSelected && Current.points[index].target is {anchor:"socket"};
        bool HasLinkedEnd => Current is { } path && (path.points[0].target?.anchor=="socket" ||
            path.points[path.points.Count-1].target?.anchor=="socket");
        bool CanRaisePoint => index>=0 && index<Current.points.Count && (!BoundPoint || SocketEndpoint) &&
            !owner.Anchors.IsFlagstone(Current) && Current.curve is not OffsetBezierPath { fittedToEdge:true };
        bool houseMenuOpen;
        internal bool FreeEnd => EndpointSelected && !addingPoints && !PlacingEndpoint &&
            !Fitted && !BoundPoint && owner.Anchors.SupportsEntrance(Current);
        internal bool AddingBuilding => houseMenuOpen && FreeEnd;
        internal string AddPoint => AddingBuilding ? Current.points[index].id : null;
        BuildingDocument previewDocument;
        public override bool PlacingEndpoint => placement != null;
        internal override bool EditingRailing => Current?.IsRailing == true;
        protected override string HostAfterRemoval => (Current.curve as OffsetBezierPath)?.edgeHostId ?? base.HostAfterRemoval;
        protected override string PointKey => index >= 0 && index < Current.points.Count ? Current.points[index].id : null;
        protected override int ResolvePoint(string key,int fallback) => Current.points.FindIndex(point => point.id == key);
        public bool EndpointSelected=>IsEditing&&!selectingPath&&Current!=null&&(index==0||index==Current.points.Count-1);
        BoardwalkNode Current=>owner.Session?.Document.Find(editingId) as BoardwalkNode;
        bool Fitted=>Current?.curve is OffsetBezierPath {fittedToEdge:true};

        SnapCurveEdge slidingEdge;
        Vector2 slideLimits,slideRange;
        Vector2 slidePress,slideGrab;
        bool slidingStart,slideMoved;
        int slideRevision;
        string selectedRailEnd;
        int DisplayedIndex(BoardwalkNode path)=>slidingEdge!=null ? (slidingStart?0:path.points.Count-1) :
            insertedPoint!=null && previewDocument!=null ? insertionSegment+1 : index;

        void ResizeFitted(BuildingDocument doc,Vector2 range)
        {
            var rail=(BoardwalkNode)doc.Require(editingId);
            var fit=(OffsetBezierPath)rail.curve;
            var result=slidingEdge.Fit(owner.FindDefinition(rail.definitionId),fit.edgeHostId,rail.parentId,range);
            result.PathAdjustment=rail.lateralOffset;
            var before=BezierPathSlice.Times(fit.edgeFrom,fit.edgeTo,slidingEdge.SpanCount);
            var after=BezierPathSlice.Times(range.x,range.y,slidingEdge.SpanCount);
            if(before.Count!=rail.points.Count)return;
            for(int i=0;i<after.Count;i++)
            {
                int old=i==0?0:i==after.Count-1?before.Count-1:
                    before.FindIndex(1,before.Count-2,t=>Mathf.Abs(t-after[i])<.00001f);
                if(old<0)continue;
                result.points[i].id=rail.points[old].id;
                if(Mathf.Abs(before[old]-after[i])<.00001f)
                    result.points[i].target=rail.points[old].target?.Copy();
            }
            // Rebase links in host-span coordinates. A local fraction on a shortened
            // cubic no longer refers to the same post, even when the point IDs survive.
            var resolver=owner.CreateAnchorResolver(doc);
            var updates=new List<(BoardwalkPointData point,PathAnchorReference link,Vector3 local)>();
            foreach(var child in doc.nodes.OfType<BoardwalkNode>())
            for(int i=0;i<child.points.Count;i++)
            {
                var p=child.points[i];
                if(p.target?.targetId!=rail.id)continue;
                var link=p.target.Copy();
                int old=rail.points.FindIndex(k=>k.id==link.pointId);
                if(old<0)continue;
                float station=before[old];
                if(link.anchor=="edge")station=Mathf.Lerp(station,before[old+1],link.t);
                if(link.anchor=="point" && result.points.Any(k=>k.id==link.pointId))continue;
                if(station<after[0]-.00001f || station>after[^1]+.00001f || link.anchor!="edge")
                {
                    updates.Add((p,null,resolver.LocalPoints(child)[i]));
                    continue;
                }
                int span=0;
                while(span<after.Count-2 && station>after[span+1])span++;
                link.pointId=result.points[span].id;
                link.endPointId=result.points[span+1].id;
                link.t=Mathf.InverseLerp(after[span],after[span+1],station);
                updates.Add((p,link,p.position));
            }
            foreach(var update in updates)
            {
                update.point.position=update.local;
                update.point.target=update.link;
            }
            rail.curve=result.curve;
            rail.transform=result.transform;
            if(doc.Find(fit.edgeHostId) is BoardwalkNode)
                BoardwalkRailingCut.ConnectCornerPosts(doc,owner.CreateAnchorResolver(doc),rail.id);
        }

        bool BoundPoint=>index >= 0 && Current?.points[index].target!=null;
        protected override void RemovePoint() => Run(Remove);
        protected override void DetachPoint() => Run(Detach);
        protected override void CancelGesture()
        {
            if(resizingPanel){CancelPanelHeight();return;}
            CancelWidthAdjustment();
            if (dragging) CancelDrag();
        }
        protected override void CancelInput()
        {
            if(resizingPanel){CancelPanelHeight();return;}
            if (adjustingWidth) CancelWidthAdjustment();
            else if (dragging) CancelPointerDrag();
        }
        protected override void EndTools()
        {
            CloseHouseMenu();
            if (owner && owner.hierarchyToggle) owner.hierarchyToggle.interactable = true;
        }
        protected override bool CloseExtraTool()
        {
            if (!houseMenuOpen) return false;
            CloseHouseMenu();
            return true;
        }
        public void RefreshEndpointActions()
        {
            if(!IsEditing || Current == null)return;
            owner.selectionActions.SetActive(false);
            Present(index, Current.points.Count, BoundPoint || Fitted, FreeEnd && !owner.portUI);
            if(Fitted)view.addPointsTool.interactable=false;
            if(Fitted){view.remove.gameObject.SetActive(false);view.pathWidth.interactable=false;}
            if(!FreeEnd)CloseHouseMenu();
        }
        public void ToggleHouseMenu()
        {
            if(!FreeEnd)return;
            if(houseMenuOpen){CloseHouseMenu();return;}
            houseMenuOpen=true;
            if(owner.portUI)return;
            var handler=owner.GetComponent<HouseBuildingHandler>();
            owner.hierarchyPanel.SetActive(false);
            owner.inventoryPanel.SetActive(true);
            owner.ShowInventoryChoices(handler.CanAttachToBoardwalk,CreateEndpointBuilding);
            owner.RefreshPathShortcuts(this);
        }

        internal void CloseHouseMenu()
        {
            if(!houseMenuOpen)return;
            houseMenuOpen=false;
            if(owner && !owner.portUI){owner.inventoryPanel.SetActive(false);owner.BuildInventoryMenu();}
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
            CancelGesture();
            index = Current.points.FindIndex(point => point.id == pointId);
            addingPoints = selectingPath = false;
            pickedPathId = null;
            openedFrame = Time.frameCount;
            if(owner.portUI)houseMenuOpen=FreeEnd;
            Refresh();
        }

        internal void CreateEndpointBuilding(BuildingDefinition definition)
        {
            try
            {
                if (!FreeEnd || !owner.Available(definition)) return;
                var pathId = editingId;
                var pointId = Current.points[index].id;
                var id = owner.GetComponent<HouseBuildingHandler>().AttachBuildingToBoardwalk(definition, pathId, index);
                houseEndpoints[id] = (pathId, pointId);
                CloseHouseMenu();End();owner.SelectNode(id);owner.status.text=definition.displayName+GameText.Get("BoardwalkPathEditor.CreateEndpointBuilding");
            }
            catch(Exception error){owner.status.text=error.Message;}
        }
        void Run(Action action){try{action();Refresh();owner.status.text=GameText.Get("BoardwalkPathEditor.Run");}catch(Exception e){owner.RestorePreview();Refresh();owner.status.text=e.Message;}}
        protected override float Adjustment => Current.PathAdjustment;
        protected override Vector2 AdjustmentRange
        {
            get
            {
                float limit = Current.curve is OffsetBezierPath { fittedToEdge:true }
                    ? Mathf.Max(5f, Current.transform.scale * 2.5f) : 5f;
                return new Vector2(Current.IsRailing ? -limit : .8f,limit);
            }
        }
        protected override void ApplyAdjustment(BuildingDocument document,string id,float value)
        {
            ((BoardwalkNode)document.Require(id)).PathAdjustment = value;
            RefitDeckRails(document,id);
        }
        protected override void PreviewAdjustment(float value)
        {
            var preview = owner.Session.Document.Copy();
            ApplyAdjustment(preview,editingId,value);
            owner.PreviewDocument(preview);
        }
        protected override void ResetAdjustmentPreview() => owner.RestorePreview();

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
                if (owner.PickCurvePath(ray,out var hit) == null ||
                    hit.normal.y < .5f || !hit.collider.GetComponent<BoardwalkViewCurrent>()) return;
                var view = hit.collider.GetComponentInParent<NodeView>();
                path = view ? connectedPaths.Find(candidate => candidate.id == view.Id) : null;
                if (path == null || path.IsRailing || !owner.Anchors.TryPickEdge(path, owner.sceneCamera, pointer, 2000f, out at, centerline: true)) return;
                insertPosition = new Vector3(hit.point.x, at.position.y, hit.point.z);
            }
            if (path.points.Count >= 24) { owner.status.text = GameText.Get("BoardwalkPathEditor.BeginInsertDrag"); return; }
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
            if (owner.Anchors.SupportsEntrance(path) && owner.Anchors.FollowsSurface(path))
            {
                var knots = owner.Anchors.LocalPoints(path);
                float grade = PathAnchorResolver.AuthoredGrade(path,knots[segment],knots[segment+1],segment,at.t);
                start.y = preview.y = path.transform.position.y + grade * path.transform.scale;
            }
            insertedPoint = BoardwalkPointData.Free(owner.SelectedObject.InverseTransformPoint(start));
            insertionSegment = segment;
            insertionParameter = at.t;
            previewDocument = null;
            pendingAnchor = null;
            moved = false;
            dragging = true;
            Refresh();
        }

        internal static void InsertPoint(BuildingDocument document, string id, int segment, float t, BoardwalkPointData inserted)
        {
            var points = ((BoardwalkNode)document.Require(id)).points;
            if (points.Count >= 24) throw new InvalidOperationException(GameText.Get("BoardwalkPathEditor.BeginInsertDrag"));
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
            owner.Session.Execute(GameText.Get("BoardwalkPathEditor.Remove"), doc =>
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
        void Detach(){if(Fitted)
            {
                owner.Session.Execute(GameText.Get("BoardwalkPathEditor.Detach"),doc=>{
                    var rail=(BoardwalkNode)doc.Require(editingId);
                    var fit=(OffsetBezierPath)rail.curve;
                    var resolver=owner.CreateAnchorResolver(doc);
                    var knots=resolver.LocalPoints(rail);
                    for(int i=0;i<rail.points.Count;i++)
                        rail.points[i].position=resolver.SurfacePoint(rail,knots,i/(float)(knots.Count-1));
                    if(rail.parentId==fit.edgeHostId)rail.parentId=doc.Require(fit.edgeHostId).parentId;
                    fit.fittedToEdge=false;fit.keepElevation=true;fit.edgeHostId=null;fit.edgeKey=null;fit.Adjustment=0;fit.edgeFrom=0;fit.edgeTo=1;
                });return;
            }
            if(!BoundPoint)return;string id=editingId;var local=owner.Anchors.LocalPoints(Current)[index];owner.Session.Execute(GameText.Get("BoardwalkPathEditor.Detach.2"),doc=>{var point=((BoardwalkNode)doc.Require(id)).points[index];point.position=local;point.target=null;RefitDeckRails(doc,id);});}
        protected override void Refresh()
        {
            if (!IsEditing || Current == null) return;
            if(index>0 && Fitted && Current.points[^1].id==selectedRailEnd)index=LastEndpointIndex;
            index = Mathf.Clamp(index, -1, Current.points.Count - 1);
            selectedRailEnd=Fitted && index==LastEndpointIndex?Current.points[^1].id:null;
            view.adjustmentCaption.text = owner.Anchors.IsFlagstone(Current) ? GameText.Get("BoardwalkPathEditor.Refresh") : Current.IsRailing ? GameText.Get("BoardwalkPathEditor.Refresh.2") : GameText.Get("BoardwalkPathEditor.Refresh.3");
            RefreshEndpointActions();
        }
        internal override bool CapturesDrag(Vector2 pixel)
        {
            if(dragging || adjustingWidth || !owner.SelectedObject || Current==null)return true;
            if(HasPanelHandle && CurveScreenHandles.ArrowDistance(owner.sceneCamera,PanelGrip(Current.panelHeight),Vector3.up,pixel)<=12f)return true;
            if(selectingPath)return false;
            hoveredPointPath=null;
            PickNetworkPoint(pixel);
            if(hoveredPointPath!=null)return true;
            if(!addingPoints && CanRaisePoint && pointHeight.HitsArrow(owner.sceneCamera,
                owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[index]),pixel))return true;
            return owner.PickCurvePath(owner.sceneCamera.ScreenPointToRay(pixel),out _)!=null ||
                (!Fitted && TryPickNetworkEdge(pixel,BranchClickRange,out _,out _,out _));
        }

        void TogglePoint(int knot)
        {
            string id=editingId;
            Run(()=>{
                owner.Session.Execute("切换路径节点",doc=>{
                    var point=((BoardwalkNode)doc.Require(id)).points[knot];
                    point.corner=!point.corner;
                    RefitDeckRails(doc,id);
                });
                index=knot;
            });
        }

        internal override bool ContextCorner(Vector2 press,Vector2 release)
        {
            if(selectingPath || dragging || adjustingWidth || !owner.SelectedObject || Current==null || Fitted)return false;
            hoveredPointPath=null;
            PickNetworkPoint(press);
            if(hoveredPointPath!=Current)return false;
            int knot=hoveredPointIndex;
            hoveredPointPath=null;
            PickNetworkPoint(release);
            if(hoveredPointPath!=Current || hoveredPointIndex!=knot || knot==0 || knot==LastEndpointIndex)return false;
            TogglePoint(knot);
            return true;
        }

        protected override void EditPath(IslandPointer mouse, Vector2 pointer, Ray ray, bool overUI)
        {
            if(slidingEdge!=null)
            {
                if(owner.Session.Revision!=slideRevision || !mouse.leftButton.isPressed && !mouse.leftButton.wasReleasedThisFrame)
                {
                    CancelDrag();
                    return;
                }
                if(mouse.leftButton.wasReleasedThisFrame)
                {
                    // Commit the last displayed range. A release can have a different
                    // mouse sample, camera pose or UI target from the previous frame.
                    var fit=(OffsetBezierPath)Current.curve;
                    if(previewDocument!=null && !slideRange.Equals(new Vector2(fit.edgeFrom,fit.edgeTo)))
                        Run(()=>owner.Session.Execute(GameText.Get("BoardwalkPathEditor.EditPath"),doc=>ResizeFitted(doc,slideRange)));
                    else if(previewDocument!=null)owner.RestorePreview();
                    slidingEdge=null;dragging=false;previewDocument=null;
                    if(Current!=null)index=slidingStart?0:LastEndpointIndex;
                    Refresh();
                    return;
                }
                if((pointer-slidePress).sqrMagnitude<4f)
                {
                    if(slideMoved)
                    {
                        var fit=(OffsetBezierPath)Current.curve;
                        slideRange=new Vector2(fit.edgeFrom,fit.edgeTo);
                        slideMoved=false;
                        previewDocument=null;
                        owner.RestorePreview();
                    }
                    return;
                }
                slideMoved=true;
                float distance=float.PositiveInfinity;
                if(slidingEdge.TryPickAttachment(owner.sceneCamera,pointer+slideGrab,ref distance,out _,out float t,slideLimits))
                {
                    var previousRange=slideRange;
                    if(slidingStart)slideRange.x=Mathf.Clamp(t,slideLimits.x,slideRange.y-.001f);
                    else slideRange.y=Mathf.Clamp(t,slideRange.x+.001f,slideLimits.y);
                    if(!previousRange.Equals(slideRange))
                    {
                        previewDocument=owner.Session.Document.Copy();
                        ResizeFitted(previewDocument,slideRange);
                        RefreshConnectedPaths();
                        owner.PreviewBoardwalks(previewDocument,connectedPaths);
                    }
                    owner.HighlightRailingEdge(slidingEdge,slideRange);
                }
                return;
            }
            hoveredPointPath = null;
            if (!dragging && !overUI)
                PickNetworkPoint(pointer);
            BuildingNode otherPath = null;
            if (hoveredPointPath == null && !addingPoints && !dragging && !overUI &&
                owner.PickCurvePath(ray,out _) is BuildingNode hitPath &&
                hitPath.id != editingId)
                otherPath = hitPath;
            if (hoveredPointPath != null || otherPath != null)
            {
                branchHoverAmount = 0f;
                insertHint = null;
            }
            else
                UpdateBranchHover(pointer, !Fitted && !addingPoints && !dragging && !overUI);
            if (dragging)
            {
                if(!PlacingEndpoint && !raisingPoint && !Fitted &&
                    (insertedPoint!=null || index>0 && index<LastEndpointIndex) && mouse.HoldingCorner(out bool complete))
                {
                    if(!complete)return;
                    if(insertedPoint!=null)
                    {
                        insertedPoint.corner=true;
                        FinishInsert();
                    }
                    else
                    {
                        dragging=false;
                        pendingAnchor=null;
                        previewDocument=null;
                        TogglePoint(index);
                    }
                    return;
                }
                if (PlacingEndpoint || mouse.leftButton.isPressed || (insertedPoint != null && mouse.leftButton.wasReleasedThisFrame))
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
                bool confirm = mouse.leftButton.wasReleasedThisFrame;
                if (PlacingEndpoint && confirm)
                {
                    float threshold = EventSystem.current ? EventSystem.current.pixelDragThreshold : 5f;
                    bool openingClick = placement.OpeningPress.HasValue && (pointer - placement.OpeningPress.Value).sqrMagnitude < threshold * threshold;
                    placement.OpeningPress = null;
                    confirm = !overUI && !openingClick;
                }
                if (confirm)
                {
                    if (PlacingEndpoint)
                    {
                        var first = owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[0]);
                        if (Vector3.ProjectOnPlane(preview - first, Vector3.up).sqrMagnitude < .0625f)
                        {
                            owner.status.text = GameText.Get("BoardwalkPathEditor.EditPath.2");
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
                else if(Fitted)return;
                else if (addingPoints || (owner.PathGrid && insertHint.HasValue)) BeginInsertDrag(ray, pointer);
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
            selectedRailEnd=null;
            index = hoveredPointIndex;
            if(owner.portUI)houseMenuOpen=FreeEnd;
            Refresh();
            if(Fitted)
            {
                if(!EndpointSelected)return;
                var doc=owner.Session.Document;
                var fit=(OffsetBezierPath)Current.curve;
                var host=doc.Require(fit.edgeHostId);
                var type=owner.DefinitionForNode(host);
                var edge=type.edgeProvider.RailingEdges(doc,host,type,owner.Anchors).FirstOrDefault(e=>e.Key==fit.edgeKey);
                if(edge==null)return;
                slideRange=new Vector2(fit.edgeFrom,fit.edgeTo);
                slideLimits=edge.RailingRanges.FirstOrDefault(r=>r.x<=slideRange.x+.0001f && r.y>=slideRange.y-.0001f);
                if(slideLimits.y-slideLimits.x<.001f)return;
                foreach(var other in doc.nodes.OfType<BoardwalkNode>())
                    if(other.id!=editingId && other.curve is OffsetBezierPath {fittedToEdge:true} f && f.edgeHostId==host.id && f.edgeKey==edge.Key)
                    {
                        if(f.edgeTo<=slideRange.x)slideLimits.x=Mathf.Max(slideLimits.x,f.edgeTo);
                        if(f.edgeFrom>=slideRange.y)slideLimits.y=Mathf.Min(slideLimits.y,f.edgeFrom);
                    }
                slidingStart=index==0;
                slidePress=pointer;
                slideMoved=false;
                slideRevision=owner.Session.Revision;
                var station=slidingStart?slideRange.x:slideRange.y;
                slideGrab=(Vector2)owner.sceneCamera.WorldToScreenPoint(edge.WorldPoint(station))-pointer;
                hoveredPointPath=null;
                previewDocument=null;
                slidingEdge=edge;dragging=true;return;
            }
            if (BoundPoint && !SocketEndpoint) return;
            start = owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[index]);
            plane = new Plane(Vector3.up, hoveredPointPosition);
            if (!plane.Raycast(ray, out float hit)) return;
            hitStart = ray.GetPoint(hit);
            if (!SocketEndpoint && owner.Anchors.SupportsEntrance(Current) && owner.Anchors.FollowsSurface(Current))
                start.y = owner.SelectedObject.TransformPoint(Current.points[index].position).y;
            preview = start;
            previewDocument = null;
            moved = false;
            pendingAnchor = null;
            dragging = true;
        }
        // One transient gesture, never serialized across a Unity script reload.
        // A branch is identified by its starting edge binding, not a second node ID.
        sealed class EndpointPlacement
        {
            public readonly int Revision;
            public readonly bool MergeCreation, OpenEntrance;
            public Vector2? OpeningPress;

            public EndpointPlacement(BoardwalkNode path, int revision, bool withRailings, IslandPointer mouse)
            {
                Revision = revision;
                MergeCreation = path.IsRailing || withRailings || path.points[0].target?.anchor == "socket";
                OpenEntrance = !path.IsRailing && path.points[0].target?.anchor == "edge";
                if (mouse != null && mouse.leftButton.isPressed) OpeningPress = mouse.position.ReadValue();
            }
        }

        [NonSerialized] EndpointPlacement placement;

        public void BeginEndpointPlacement(BoardwalkDefinition railing = null)
        {
            if (IsEditing && editingId == owner.SelectedId && Current is BoardwalkNode path && owner.SelectedObject)
            {
                placement = new EndpointPlacement(path, owner.Session.Revision, railing, IslandPointer.current);
                insertedPoint = null;
                List<Vector3> list = owner.Anchors.LocalPoints(Current);
                start = (preview = owner.SelectedObject.TransformPoint(list[LastEndpointIndex]));
                plane = new Plane(Vector3.up, start);
                pendingAnchor = null;
                previewDocument = null;
                moved = false;
                dragging = true;
                SelectLastEndpoint();
            }
        }

        Ray lastPreviewRay;
        bool lastGridSnap;
        int lastPreviewRevision;
        bool newPreviewInput;
        void UpdateEndpointPreview(Ray ray)
        {
            if (previewDocument != null && owner.Session.Revision == lastPreviewRevision &&
                lastGridSnap == owner.SnapPathEnds && ray.origin == lastPreviewRay.origin && ray.direction == lastPreviewRay.direction) return;
            if (!plane.Raycast(ray, out float distance)) return;
            lastPreviewRevision = owner.Session.Revision;
            lastPreviewRay = ray;
            lastGridSnap = owner.SnapPathEnds;
            newPreviewInput = true;
            var hit = ray.GetPoint(distance);
            var candidate = start + (hit - hitStart);
            if (PlacingEndpoint)
                candidate = owner.Anchors.ProjectEndpoint(Current, ray, hit);
            else if (!SocketEndpoint && owner.Anchors.SupportsEntrance(Current) && owner.Anchors.FollowsSurface(Current))
            {
                // Keep the grab offset, but aim at the visible slope just as for a new endpoint.
                var offset = start - hitStart;
                offset.y = 0;
                candidate = owner.Anchors.ProjectEndpoint(Current, new Ray(ray.origin + offset, ray.direction), candidate, start.y);
            }
            if (!BoardwalkNode.WithinPathBounds(owner.SelectedObject.InverseTransformPoint(candidate))) return;
            preview = candidate;
            if(SocketEndpoint && !PlacingEndpoint && insertedPoint==null)
            {
                moved=(preview-start).sqrMagnitude>.00000001f;
                return;
            }
            pendingAnchor = null;
            if (insertedPoint != null) { preview = owner.Anchors.PlaceOnIsland(Current, preview); return; }
            // Midpoints shape the deck. They never acquire a nearby socket or axis lock.
            if (owner.PathGrid && !EndpointSelected && !PlacingEndpoint)
            {
                preview=owner.Anchors.PlaceOnIsland(Current,preview);
                moved=(preview-start).sqrMagnitude>.0001f;
                return;
            }
            if (owner.TryFindAnchor(preview, editingId, out var target, out var snapped))
            {
                pendingAnchor = target;
                preview = snapped;
            }
            else if(owner.PathGrid) preview=owner.PathEndpoint(preview);
            else preview = owner.AlignOnGround(preview, editingId, false,
                owner.Anchors.LocalPoints(Current).Where((_, i) => i != index).Select(owner.SelectedObject.TransformPoint));
            if (pendingAnchor == null) preview = owner.Anchors.PlaceOnIsland(Current, preview);
            moved = (preview - start).sqrMagnitude > .0001f || pendingAnchor != null;
        }

        void CreateBranch(BoardwalkNode source, PathAnchorResolver.Anchor anchor)
        {
            try
            {
                var id = PlaceBranch(source,anchor,out var railing);
                owner.SelectNode(id);BeginEndpointPlacement(railing);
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
            float verticalOffset = source.curve.BranchBaseOffset(parentScale, owner.Anchors.SurfaceHeight(source));
            var position = anchor.position + Vector3.up * verticalOffset;
            var connection = new PathAnchorReference
            {
                targetId = parent, anchor = "edge", pointId = anchor.startId,
                endPointId = anchor.endId, t = anchor.t, side = anchor.side,
                offset = Vector3.up * (verticalOffset / parentScale)
            };
            var branch = new BoardwalkNode
            {
                id = id, parentId = source.parentId,
                definitionId = source.definitionId, panelHeight=source.panelHeight, curve = source.curve.CreateBranch(parentScale),
                transform = new NodeTransform { position = position, yaw = yaw },
                points = new System.Collections.Generic.List<BoardwalkPointData>
                {
                    new BoardwalkPointData { target = connection },
                    BoardwalkPointData.Free(Vector3.forward * 6)
                }
            };
            owner.Session.Execute(GameText.Get("BoardwalkPathEditor.PlaceBranch"), doc =>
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
                owner.Session.Execute(GameText.Get("BoardwalkPathEditor.FinishInsert"), doc => { InsertPoint(doc, editingId, insertionSegment, insertionParameter, point); RefitDeckRails(doc,editingId); });
                index = insertionSegment + 1;
            });
        }

        List<BoardwalkNode> RefitDeckRails(BuildingDocument doc,string edgeHostId)=>RefitDeckRails(owner,doc,edgeHostId);
        internal static List<BoardwalkNode> RefitDeckRails(IslandBuildingEditor owner,BuildingDocument doc,string edgeHostId)
        {
            if (doc.Find(edgeHostId) is not BoardwalkNode deck || deck.IsRailing) return new List<BoardwalkNode>();
            var decks = new HashSet<string> { edgeHostId };
            BuildCurveEdgesController.ExpandConnectedDecks(doc.nodes.OfType<BoardwalkNode>(),decks);
            return owner.RefitEdgeAttachments(doc,decks);
        }

        // Resolve the same endpoint, including an unusable snap target, for preview and commit.
        void ApplyEndpoint(BuildingDocument doc, Vector3 local, PathAnchorReference target,bool follow=false)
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
            BoardwalkAnchorGrowth.Edit(doc,editingId,index,owner.CreateAnchorResolver,path=>{
                path.points[index].position=local;
                path.points[index].target=target?.Copy();
                if(follow)owner.FollowBoardwalkEndpoints(doc,path,index,preview-start,false);
            });
        }
        void MovePoint(BuildingDocument doc,Vector3 local,PathAnchorReference target,bool movingSocket)
        {
            if(!movingSocket)ApplyEndpoint(doc,local,target,HasLinkedEnd);
            else BoardwalkAnchorGrowth.Edit(doc,editingId,index,owner.CreateAnchorResolver,
                path=>owner.FollowBoardwalkEndpoints(doc,path,index,preview-start,true));
        }
        void FinishDrag()
        {
            raisingPoint=false;
            if (insertedPoint != null) { FinishInsert(); return; }
            if(HasLinkedEnd && previewDocument!=null)owner.ShowSocketMove(previewDocument,true);
            var gesture = placement;
            bool newPath = gesture != null;
            bool newRail = newPath && Current.IsRailing;
            placement = null;
            dragging = false;
            previewDocument = null;
            if (!moved && gesture?.OpenEntrance != true) { owner.RestorePreview(); Refresh(); return; }
            var local = owner.SelectedObject.InverseTransformPoint(preview);
            var target = pendingAnchor;
            pendingAnchor = null;
            void Apply(BuildingDocument doc)
            {
                // A new span grows away from its fixed start. Only edits to an existing span drive buildings.
                if (moved && newPath) ApplyEndpoint(doc,local,target);
                else if (moved) MovePoint(doc,local,target,SocketEndpoint);
                if (gesture?.OpenEntrance == true) BoardwalkRailingCut.OpenEntrance(doc, (BoardwalkNode)doc.Require(editingId), owner.CreateAnchorResolver(doc));
                if(!SocketEndpoint || newPath || !moved)RefitDeckRails(doc,editingId);
            }
            Run(() =>
            {
                if (gesture?.MergeCreation == true) owner.Session.ExecuteAutomatic(newRail ? GameText.Get("BoardwalkPathEditor.FinishDrag") : GameText.Get("BoardwalkPathEditor.FinishDrag.2"),Apply,gesture.Revision);
                else owner.Session.Execute(GameText.Get("BoardwalkPathEditor.FinishDrag.3"),Apply);
                if (newPath) index = LastEndpointIndex;
            });
        }

        void LateUpdate()
        {
            if(resizingPanel||slidingEdge!=null||!dragging||!IsEditing||Current==null||!owner.SelectedObject)return;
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
            if(HasLinkedEnd && !PlacingEndpoint)
            {
                if(previewDocument!=null)owner.ShowSocketMove(previewDocument,true);
                bool movingSocket=SocketEndpoint;
                MovePoint(document,owner.SelectedObject.InverseTransformPoint(preview),pendingAnchor,movingSocket);
                if(!movingSocket)RefitDeckRails(document,editingId);
                owner.PreviewSocketMove(document,editingId);
                previewDocument=document;
                return;
            }
            ApplyEndpoint(document,owner.SelectedObject.InverseTransformPoint(preview),pendingAnchor);
            previewDocument=document;
            var paths = connectedPaths.Concat(RefitDeckRails(document,editingId)).Distinct();
            owner.PreviewBoardwalks(document,paths);
        }
        void CancelPointerDrag()
        {
            bool discard = PlacingEndpoint && (Current.IsRailing || Current.points[0].target?.anchor=="socket") && placement.Revision == owner.Session.Revision;
            var source = discard ? Current.points[0].target?.targetId : null;
            CancelDrag();
            if (!discard) return;
            owner.Session.Undo();
            if (owner.Session.Document.Find(source) != null) owner.SelectNode(source);
            owner.status.text=GameText.Get("BoardwalkPathEditor.CancelPointerDrag");
        }

        void CancelDrag(){
            if(HasLinkedEnd && previewDocument!=null)owner.ShowSocketMove(previewDocument,true);
            slidingEdge=null;
            raisingPoint=false;
            var gesture = placement;
            placement = null;
            insertedPoint = null;
            dragging = false;
            previewDocument = null;
            if (gesture?.OpenEntrance == true && Current != null)
                owner.Session.Execute(GameText.Get("BoardwalkPathEditor.CancelDrag"), doc => BoardwalkRailingCut.OpenEntrance(doc, (BoardwalkNode)doc.Require(editingId), owner.CreateAnchorResolver(doc)));
            owner.RestorePreview();
            Refresh();
        }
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
            float nearest = IslandPointer.HitRadius(18f);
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

            if (canPick && (owner.PathGrid || target < .5f) && !Current.IsRailing &&
                owner.Anchors.TryPickEdge(Current,owner.sceneCamera,pointer,12f,out var at,centerline:true))
            {
                var center=at.position + Vector3.up * (owner.Anchors.SurfaceHeight(Current) * Current.transform.scale);
                if(target==0 || !owner.PathGrid || CurveScreenHandles.Distance(owner.sceneCamera,center,pointer)
                    <= CurveScreenHandles.Distance(owner.sceneCamera,branchHoverPosition,pointer))
                {
                    insertHint=center;
                    target=0;
                }
            }
            branchHoverAmount = Mathf.MoveTowards(branchHoverAmount, target, Time.unscaledDeltaTime * 10f);
        }

        void DrawSnapRing(Vector3 point)
        {
            var p=owner.sceneCamera.WorldToScreenPoint(point);
            if(p.z<=0)return;
            var ring=new Rect(p.x-17,Screen.height-p.y-17,34,34);
            GUI.DrawTexture(ring,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.04f,.09f,.1f,.86f),4f,17f);
            ring=Rect.MinMaxRect(ring.xMin+1,ring.yMin+1,ring.xMax-1,ring.yMax-1);
            GUI.DrawTexture(ring,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(.55f,1f,.68f),2f,16f);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!IsEditing||Current==null||!owner.SelectedObject||!owner.sceneCamera)return;
            if(HasPanelHandle && (!dragging || resizingPanel))
                CurveScreenHandles.DrawArrow(owner.sceneCamera,PanelGrip(resizingPanel ? panelPreview : Current.panelHeight),Vector3.up,
                    resizingPanel ? Color.white : new Color(.48f,.95f,.7f));
            if(selectingPath || resizingPanel)return;
            var document=(dragging||adjustingWidth)&&previewDocument!=null?previewDocument:owner.Session.Document;
            var resolver=owner.CreateAnchorResolver(document);
            RefreshConnectedPaths();
            foreach (var member in connectedPaths)
            {
                if (!owner.TryGetNodeObject(member.id, out var root) || !root.activeInHierarchy) continue;
                var current = document.Find(member.id) as BoardwalkNode;
                if (current == null) continue;
                var points = resolver.LocalPoints(current);
                for (int i = 0; i < points.Count; i++)
                {
                    bool active = member.id == editingId && i == DisplayedIndex(current);
                    var color = active ? new Color(1, .75f, .2f) : new Color(.3f, 1, .8f);
                    var world=root.transform.TransformPoint(HandlePosition(resolver,current,points,i));
                    if(active && EndpointSelected && !BoundPoint && !Fitted && !raisingPoint && pendingAnchor==null && insertedPoint==null)
                        owner.DrawPathGrid(world);
                    CurveScreenHandles.Draw(owner.sceneCamera,world,color,active ? 10f : 8f);
                    if(active && !addingPoints && !PlacingEndpoint && CanRaisePoint && (!dragging || raisingPoint))
                        pointHeight.Draw(owner.sceneCamera,world,raisingPoint);
                }
            }
            if (!dragging && hoveredPointPath != null)
                CurveScreenHandles.Draw(owner.sceneCamera, hoveredPointPosition, new Color(1f, .75f, .2f), 12f);
            if (!dragging && !addingPoints && hoveredPointPath == null)
            {
                if (insertHint.HasValue && branchHoverAmount < .5f)
                    CurveScreenHandles.Draw(owner.sceneCamera,insertHint.Value,new Color(1,.94f,.76f),9,true);
                else if (branchHoverPathId == editingId && branchHoverAmount > .001f)
                    CurveScreenHandles.Draw(owner.sceneCamera,branchHoverPosition,
                        new Color(.55f,1f,.35f,branchHoverAmount),Mathf.Lerp(4f,13f,branchHoverAmount),true);
            }
            if (dragging && pendingAnchor != null) DrawSnapRing(preview);
        }


        protected override int LastEndpointIndex => Current.points.Count - 1;
    }
}
