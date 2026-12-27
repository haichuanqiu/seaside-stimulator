using System;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    public class BezierStairPathTool : CurvePathTool
    {
        internal BezierStairHandler stairHandler;
        int revision, resolvedFrame = -1, hoverSpan = -1;
        float hoverT;
        bool inserting;
        RibbonBezierPath insertionPath;
        Vector3[] resolved, dragStart, previewControls;
        Vector3 original, preview, initialHit;
        Vector2 pressPointer,anchorGrab;
        bool pointerMoved;
        Plane dragPlane;
        StairEdgeAnchor dragAnchor;
        CurveScreenHandles.HeightDrag endpointHeight;
        bool raisingEndpoint;

        BezierStairNode Current => IsEditing ? owner.Session.Document.Find(editingId) as BezierStairNode : null;
        bool Editing => IsEditing && Current != null;
        int Last => (Current.path.Points.Count - 1) * 3;
        int Knot => index < 0 ? -1 : (index + 1) / 3;
        bool VisibleControl(int i)
        {
            if (i%3==0) return true;
            var knots=(insertionPath ?? Current.path).Points;
            int last=(knots.Count-1)*3;
            return (i==1 && Knot==0 && knots[1].rightAngleTurn==0) ||
                   (i==last-1 && Knot==last/3 && knots[^2].rightAngleTurn==0);
        }
        StairEdgeAnchor AnchorAt(int i) => i == 0 ? Current.startAnchor : i == Last ? Current.endAnchor : null;
        Vector3[] Points
        {
            get
            {
                if (resolvedFrame != Time.frameCount)
                {
                    resolved = stairHandler.ResolvedPoints(Current,owner.Session.Document,owner.Anchors);
                    resolvedFrame = Time.frameCount;
                }
                return resolved;
            }
        }

        internal override string EditHint => GameText.Get("BezierStairPathTool.EditHint");

        protected override void SelectionChanged() => resolvedFrame = hoverSpan = -1;

        protected override float Adjustment => Current.width;
        protected override Vector2 AdjustmentRange => new Vector2(.25f,20f);
        protected override void ApplyAdjustment(BuildingDocument document,string id,float value)
        {
            var stair=(BezierStairNode)document.Require(id);
            var controls=owner.CreateAnchorResolver(document).StairControls(stair);
            stair.width=value;
            BezierStairNode.SimplifyControls(controls,stair.path,stair.startAnchor!=null,stair.endAnchor!=null);
            stair.path.SetControlPoints(controls);
        }
        protected override void PreviewAdjustment(float value)
        {
            var controls=(Vector3[])Points.Clone();
            BezierStairNode.SimplifyControls(controls,Current.path,Current.startAnchor!=null,Current.endAnchor!=null,value);
            ShowPreview(controls,value);
        }

        protected override void Refresh()
        {
            if (!Editing) return;
            if (revision != owner.Session.Revision)
            {
                resolvedFrame = -1;
                CancelGesture();
                revision = owner.Session.Revision;
            }
            if (!inserting) index = Mathf.Clamp(index,-1,Last);
            bool selected = index >= 0 && !inserting;
            bool bound = selected && AnchorAt(3*Knot) != null;
            view.adjustmentCaption.text = GameText.Get("BezierStairPathTool.Refresh");
            Present(selected ? Knot : -1,Current.path.Points.Count,bound);


        }

        void ShowPreview(Vector3[] controls,float width)
        {
            if (owner.SelectedObject && owner.SelectedId == editingId)
                stairHandler.PreviewGeometry(Current,owner.SelectedObject.gameObject,controls,width,insertionPath ?? Current.path);
        }

        protected override void CancelGesture()
        {
            CancelWidthAdjustment();
            bool restore = dragging;
            dragging = inserting = raisingEndpoint = false;
            insertionPath = null;
            dragCandidate=null;
            previewControls = dragStart = null;
            if (restore && Editing) ShowPreview(Points,Current.width);
        }

        protected override void RemovePoint()
        {
            if (!CanUsePathActions || index < 0 || Last <= 3) return;
            int knot = Knot;
            var resolvedBeforeRemoval=Points;
            owner.Session.Execute(GameText.Get("BezierStairPathTool.RemovePoint"),doc =>
            {
                var stair = (BezierStairNode)doc.Require(editingId);
                if(stair is SlideNode)stair.path.SetControlPoints(resolvedBeforeRemoval);
                if (knot == 0) stair.startAnchor = null;
                if (knot == stair.path.Points.Count-1) stair.endAnchor = null;
                stair.path.Points.RemoveAt(knot);
                stair.path.Points[0].rightAngleTurn=stair.path.Points[^1].rightAngleTurn=0;
                if(stair is SlideNode)
                {
                    stair.path.Points[0].heightPinned=stair.path.Points[^1].heightPinned=false;
                    var controls=stair.path.GetControlPoints();
                    BezierStairNode.SimplifyControls(controls,stair.path,true,true);
                    stair.path.SetControlPoints(controls);
                }
            });
            resolvedFrame = -1;
            index = Mathf.Min(3*knot,Last);
            Refresh();
        }

        protected override void DetachPoint()
        {
            if (!CanUsePathActions || index < 0 || AnchorAt(3*Knot) == null) return;
            var controls = Points;
            bool first = Knot == 0;
            owner.Session.Execute(GameText.Get("BezierStairPathTool.DetachPoint"),doc =>
            {
                var stair = (BezierStairNode)doc.Require(editingId);
                stair.path.SetControlPoints(controls);
                if (first) stair.startAnchor = null;
                else stair.endAnchor = null;
            });
            resolvedFrame = -1;
            Refresh();
        }

        static void MoveControl(Vector3[] controls, int i, Vector3 position)
        {
            if (i % 3 == 0)
            {
                var delta = position - controls[i];
                if (i > 0) controls[i - 1] += delta;
                if (i + 1 < controls.Length) controls[i + 1] += delta;
            }
            controls[i] = position;
        }

        void FindInsertion(Transform root, Vector2 pointer, RaycastHit? treadHit)
        {
            hoverSpan = -1;
            var camera = owner.sceneCamera;
            var controls = Points;
            var stairView=root.GetComponent<BezierStairView>();
            var layout=stairView?.Layout;
            int? hitFlight=treadHit.HasValue ? stairView?.HitFlight(treadHit.Value) : null;
            if (hitFlight == -1) return;
            for (int i = 0; i < controls.Length; i++)
                if (!addingPoints && VisibleControl(i) && CurveScreenHandles.Distance(camera,root.TransformPoint(controls[i]),pointer) < 14f) return;

            const int samples = 24;
            var localHit = treadHit.HasValue ? root.InverseTransformPoint(treadHit.Value.point) : default;
            float best = treadHit.HasValue ? float.PositiveInfinity : 12f * 12f;
            for (int span = 0; span < Last / 3; span++)
            {
                if (hitFlight.HasValue && hitFlight.Value != span) continue;
                Vector3 Sample(float t) => layout?.FlightPoint(span,t) ?? BezierStairView.EvaluateSpan(controls,span,t);
                if (layout!=null &&
                    ((Current.path.Points[span].rightAngleTurn!=0 && CurveScreenHandles.Distance(camera,root.TransformPoint(Sample(0)),pointer)<9f) ||
                     (Current.path.Points[span+1].rightAngleTurn!=0 && CurveScreenHandles.Distance(camera,root.TransformPoint(Sample(1)),pointer)<9f)))
                    continue;
                var previous = Sample(0);
                var previousPixel = camera.WorldToScreenPoint(root.TransformPoint(previous));
                for (int j = 1; j <= samples; j++)
                {
                    var local = Sample(j / (float)samples);
                    var nextPoint = camera.WorldToScreenPoint(root.TransformPoint(local));
                    // A hit on the side of a wide tread can project over another step on
                    // screen. Locate it across the tread in plan, using height to break ties.
                    var delta = treadHit.HasValue ? new Vector2(local.x-previous.x,local.z-previous.z) : (Vector2)(nextPoint-previousPixel);
                    var offset = treadHit.HasValue ? new Vector2(localHit.x-previous.x,localHit.z-previous.z) : pointer-(Vector2)previousPixel;
                    if (previousPixel.z > 0 && nextPoint.z > 0 && delta.sqrMagnitude > 1e-10f)
                    {
                        float u = Mathf.Clamp01(Vector2.Dot(offset,delta) / delta.sqrMagnitude);
                        float distance = (offset-u*delta).sqrMagnitude;
                        if (treadHit.HasValue)
                        {
                            // The physical tread is horizontal while its guide slopes. Allow one riser.
                            float dy = Mathf.Max(0f,Mathf.Abs(localHit.y-Mathf.Lerp(previous.y,local.y,u))-.28f/root.lossyScale.y);
                            distance += dy*dy;
                        }
                        if (distance < best)
                        {
                            best = distance;
                            hoverSpan = span;
                            hoverT = (j - 1 + u) / samples;
                        }
                    }
                    previous = local;
                    previousPixel = nextPoint;
                }
            }
            if (hoverT <= .0001f || hoverT >= .9999f) hoverSpan = -1;
        }

        protected override void BeforeInput()
        {
            if (revision != owner.Session.Revision) Refresh();
        }

        bool CanRaiseKnot => index >= 0 && index <= Last && index % 3 == 0 &&
            (index == 0 || index == Last || Current is SlideNode || Current.path.Points[index / 3].rightAngleTurn != 0);

        bool BeginEndpointHeightDrag(Vector2 pointer)
        {
            if (dragging || addingPoints || selectingPath || !Editing || !CanRaiseKnot)
                return false;
            var point = owner.SelectedObject.TransformPoint(Points[index]);
            if (!endpointHeight.Begin(owner.sceneCamera,point,pointer)) return false;
            dragStart = Points;
            previewControls = (Vector3[])dragStart.Clone();
            dragAnchor = AnchorAt(index)?.Copy();
            original = preview = point;
            dragging = raisingEndpoint = true;
            hoverSpan = -1;
            Refresh();
            return true;
        }

        protected override bool EditHeightHandle(IslandPointer mouse,Vector2 pointer,bool overUI)
        {
            if (!raisingEndpoint && (overUI || !mouse.leftButton.wasPressedThisFrame || !BeginEndpointHeightDrag(pointer)))
                return false;
            if(mouse.leftButton.wasReleasedThisFrame)FinishDrag();
            else if(mouse.leftButton.isPressed)UpdateDrag(owner.SelectedObject,pointer,default);
            else {CancelGesture();Refresh();}
            return true;
        }

        int PickHandle(Vector2 pixel,out float threshold)
        {
            int nearest=-1;
            threshold=IslandPointer.HitRadius(24f);
            var controls=Points;
            for(int i=0;i<controls.Length;i++)
            {
                if(!VisibleControl(i) || addingPoints && i%3!=0)continue;
                float distance=CurveScreenHandles.Distance(owner.sceneCamera,owner.SelectedObject.TransformPoint(controls[i]),pixel);
                if(distance<threshold){nearest=i;threshold=distance;}
            }
            return nearest;
        }

        internal override bool CapturesDrag(Vector2 pixel)
        {
            if(dragging || adjustingWidth || !owner.SelectedObject || !Editing)return true;
            if(selectingPath)return false;
            if(PickHandle(pixel,out _)>=0 || (!addingPoints && CanRaiseKnot &&
                endpointHeight.HitsArrow(owner.sceneCamera,owner.SelectedObject.TransformPoint(Points[index]),pixel)))return true;
            var hit=owner.PickCurvePath(owner.sceneCamera.ScreenPointToRay(pixel),out var surface);
            FindInsertion(owner.SelectedObject,pixel,hit?.id==editingId ? surface : (RaycastHit?)null);
            return hoverSpan>=0;
        }

        internal override bool ContextCorner(Vector2 press,Vector2 pointer)
        {
            if(!Editing || selectingPath || dragging || adjustingWidth || owner.SelectedId!=editingId ||
                !owner.SelectedObject || owner.PointerInsideHandbook(pointer))return false;
            int handle=PickHandle(press,out float distance);
            if(handle>=0 && distance<14f)
                return handle>0 && handle<Last && handle%3==0 && PickHandle(pointer,out _)==handle &&
                    ChangeCorner(handle/3,false);
            int Pick(Vector2 pixel)
            {
                var hit=owner.PickCurvePath(owner.sceneCamera.ScreenPointToRay(pixel),out var surface);
                if(hit!=null && hit.id!=editingId)return -1;
                FindInsertion(owner.SelectedObject,pixel,hit!=null ? surface : (RaycastHit?)null);
                return hoverSpan;
            }
            int span=Pick(press);
            if(span<0 || Pick(pointer)!=span)return false;
            return ChangeCorner(span+1,true);
        }

        bool ChangeCorner(int knot,bool insert)
        {
            int span=knot-1;
            var path=(RibbonBezierPath)Current.path.Copy();
            path.SetControlPoints(Points);
            if(insert)SplitFlight(path,span);
            var point=path.Points[knot].position;
            var before=Vector3.ProjectOnPlane(point-path.Points[knot-1].position,Vector3.up);
            var after=Vector3.ProjectOnPlane(path.Points[knot+1].position-point,Vector3.up);
            if(before.sqrMagnitude<.0025f || after.sqrMagnitude<.0025f)return false;
            bool straighten=insert || path.Points[knot].rightAngleTurn==0;
            path.Points[knot].rightAngleTurn=straighten ? (Vector3.Cross(before,after).y<0 ? -1 : 1) : 0;
            var controls=path.GetControlPoints();
            BezierStairNode.SimplifyControls(controls,path,true,true);
            if(insert && Current is not SlideNode)
            {
                var layout=new StairLandingLayout(controls,path.Points.Select(p=>p.rightAngleTurn).ToArray(),Current.width);
                float incoming=layout.FlightLength(span), outgoing=layout.FlightLength(span+1);
                if (Mathf.Min(incoming,outgoing)<.05f) return false;
                // Stair landings consume horizontal distance without changing elevation.
                controls[3*knot].y=Mathf.Lerp(controls[3*span].y,controls[3*knot+3].y,incoming/(incoming+outgoing));
                BezierStairNode.SimplifyControls(controls,path,true,true);
            }
            path.SetControlPoints(controls);
            owner.Session.Execute(insert?GameText.Get("BezierStairPathTool.TryInsertRightAngle"):"切换路径节点",doc=>((BezierStairNode)doc.Require(editingId)).path=path);
            index=3*knot;
            resolvedFrame=hoverSpan=-1;
            Refresh();
            return true;
        }

        protected override void EditPath(IslandPointer mouse, Vector2 pointer, Ray ray, bool overUI)
        {
            var root = owner.SelectedObject;
            if (dragging)
            {
                if (!raisingEndpoint && (inserting || index>0 && index<Last && index%3==0) &&
                    mouse.HoldingCorner(out bool complete))
                {
                    if (!complete) return;
                    bool insert=inserting;
                    int knot=index/3;
                    CancelGesture();
                    if (!(insert ? ContextCorner(pressPointer,pressPointer) : ChangeCorner(knot,false))) Refresh();
                    return;
                }
                if (mouse.leftButton.wasReleasedThisFrame) FinishDrag();
                else if (!mouse.leftButton.isPressed) { CancelGesture(); Refresh(); }
                else if(pointerMoved || (pointer-pressPointer).sqrMagnitude>=4f)
                {
                    pointerMoved=true;
                    UpdateDrag(root,pointer,ray);
                }
                return;
            }
            hoverSpan = -1;
            if (overUI) return;
            var hitPath = owner.PickCurvePath(ray,out var surface);
            FindInsertion(root,pointer,hitPath?.id == editingId ? surface : (RaycastHit?)null);
            if (!mouse.leftButton.wasPressedThisFrame) return;
            int nearest=PickHandle(pointer,out float threshold);
            if (nearest < 0 && hitPath != null && hitPath.id != editingId)
            {
                owner.SelectNode(hitPath.id);
                return;
            }
            if (hoverSpan >= 0 && (nearest < 0 || threshold > IslandPointer.HitRadius(14f)))
            {
                var path = (RibbonBezierPath)Current.path.Copy();
                path.SetControlPoints(Points);
                SplitFlight(path,hoverSpan);
                dragStart = path.GetControlPoints();
                insertionPath=path;
                BezierStairNode.SimplifyControls(dragStart,path,Current.startAnchor!=null,Current.endAnchor!=null);
                nearest = 3 * (hoverSpan+1);
                inserting = true;
            }
            else if (nearest >= 0) dragStart = Points;
            else { index = -1; Refresh(); return; }
            index = nearest;
            previewControls = (Vector3[])dragStart.Clone();
            dragAnchor = inserting ? null : AnchorAt(index)?.Copy();
            original = preview = root.TransformPoint(dragStart[index]);
            pointerMoved=false;
            pressPointer=pointer;
            if(dragAnchor!=null)
            {
                var anchorPoint=original-root.TransformVector(Vector3.up*dragAnchor.heightOffset);
                anchorGrab=(Vector2)owner.sceneCamera.WorldToScreenPoint(anchorPoint)-pointer;
            }
            dragPlane = new Plane(Vector3.up,original);
            dragging = dragPlane.Raycast(ray,out float hitDistance);
            initialHit = ray.GetPoint(hitDistance);
            if (!dragging) { inserting = false; previewControls = dragStart = null; }
            else if (inserting) PresentDrag();
            hoverSpan = -1;
            Refresh();
        }

        void UpdateDrag(Transform root,Vector2 pointer,Ray ray)
        {
            bool endpoint = index == 0 || index == dragStart.Length - 1;
            var locked = inserting ? null : AnchorAt(index);
            var previousTarget=preview;
            bool wasSnapped=dragAnchor!=null;
            if (raisingEndpoint)
            {
                preview=endpointHeight.Position(original,pointer);
                if (dragAnchor!=null)
                    dragAnchor.heightOffset=locked.heightOffset+root.InverseTransformVector(preview-original).y;
            }
            else if (locked != null)
            {
                var edge = stairHandler.Resolve(owner.Session.Document,owner.Anchors,locked);
                float distance = float.PositiveInfinity;
                if (edge != null && edge.TryPickAttachment(owner.sceneCamera,pointer+anchorGrab,ref distance,out var range,out var station))
                {
                    dragAnchor = locked.Copy();
                    dragAnchor.t = station;
                    preview = edge.WorldPoint(station)+root.TransformVector(Vector3.up*locked.heightOffset);
                    owner.HighlightRailingEdge(edge,range);
                }
            }
            else if (endpoint && owner.TryPickCurveEdge(pointer,null,256f,out var host,
                out var edge,out var range,out var station,attachment:true))
            {
                float offset=Current is SlideNode ? -.27f : 0f;
                dragAnchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = station,heightOffset=offset };
                preview = edge.WorldPoint(station)+root.TransformVector(Vector3.up*offset);
                owner.HighlightRailingEdge(edge,range);
            }
            else
            {
                dragAnchor = null;
                if (dragPlane.Raycast(ray,out float distance))
                {
                    var free=original + ray.GetPoint(distance) - initialHit;
                    preview = owner.PathGrid ? (endpoint ? owner.PathEndpoint(free) : free)
                        : owner.AlignOnGround(free,editingId,false,
                            dragStart.Where((_,i)=>i%3==0 && i != index).Select(root.TransformPoint));
                }
            }
            var local = root.InverseTransformPoint(preview);
            if ((preview-previousTarget).sqrMagnitude < .0000001f && wasSnapped==(dragAnchor!=null)) return;
            Array.Copy(dragStart,previewControls,dragStart.Length);
            if(index%3!=0)
            {
                int endpointIndex=index==1 ? 0 : dragStart.Length-1;
                var offset=local-dragStart[endpointIndex];
                offset.y=0;
                var initial=dragStart[index]-dragStart[endpointIndex]; initial.y=0;
                if(AnchorAt(endpointIndex)!=null)
                    offset=initial.normalized*Mathf.Max(.05f,Vector3.Dot(offset,initial.normalized));
                else if(offset.sqrMagnitude>.000001f) offset=offset.normalized*initial.magnitude;
                local=dragStart[endpointIndex]+offset;
            }
            MoveControl(previewControls,index,local);
            if (endpoint && !raisingEndpoint && !inserting)
            {
                int other=index==0 ? dragStart.Length-1 : 0;
                bool oppositeBound=AnchorAt(other)!=null;
                // First lay out the turn at the pointer. Translate the entire result back
                // by the shift of the untouched end, preserving the generated flight shapes.
                bool holdDragged=dragAnchor!=null || !oppositeBound;
                bool holdOther=oppositeBound || dragAnchor!=null;
                BezierStairNode.SimplifyControls(previewControls,Current.path,
                    index==0 ? holdDragged : holdOther,index==0 ? holdOther : holdDragged);
                var correction=dragStart[other]-previewControls[other];
                for (int i=0;i<previewControls.Length;i++) previewControls[i]+=correction;
            }
            else BezierStairNode.SimplifyControls(previewControls,inserting ? insertionPath : Current.path,true,true,
                draggingHeight:raisingEndpoint ? index : -1);
            PresentDrag();
        }

        BezierStairNode dragCandidate;
        void PresentDrag()
        {
            // Store the authored controls, but draw the resolved curve, including
            // automatic slopes and the normals imposed by attached endpoints.
            var stair=(BezierStairNode)Current.Copy();
            if(inserting)stair.path=(RibbonBezierPath)insertionPath.Copy();
            stair.path.SetControlPoints(previewControls);
            if(raisingEndpoint && stair is SlideNode && index>0 && index<previewControls.Length-1)
                stair.path.Points[index/3].heightPinned=true;
            if(index==0)stair.startAnchor=dragAnchor?.Copy();
            if(index==previewControls.Length-1)stair.endAnchor=dragAnchor?.Copy();
            dragCandidate=stair;
            previewControls=stairHandler.ResolvedPoints(stair,owner.Session.Document,owner.Anchors);
            ShowPreview(previewControls,Current.width);
        }

        void FinishDrag()
        {
            bool insert = inserting;
            var candidate=dragCandidate;
            dragCandidate=null;
            insertionPath=null;
            var anchor = dragAnchor;
            bool moved = (preview-original).sqrMagnitude > .000001f;
            dragging = inserting = raisingEndpoint = false;
            previewControls = dragStart = null;
            try
            {
                if (candidate!=null && (insert || moved || (AnchorAt(index) == null && anchor != null)))
                {
                    owner.Session.Execute(insert ? GameText.Get("BezierStairPathTool.FinishDrag") : GameText.Get("BezierStairPathTool.FinishDrag.2"),doc =>
                    {
                        var stair = (BezierStairNode)doc.Require(editingId);
                        stair.path=candidate.path;
                        stair.startAnchor=candidate.startAnchor;
                        stair.endAnchor=candidate.endAnchor;
                    });
                }
            }
            catch (InvalidOperationException error) { owner.status.text = error.Message; }
            resolvedFrame = -1;
            ShowPreview(Points,Current.width);
            Refresh();
        }

        void SplitFlight(RibbonBezierPath path,int span)
        {
            var layout=owner.SelectedObject.GetComponent<BezierStairView>()?.Layout;
            path.SplitSpan(span,hoverT);
            if (layout!=null) path.Points[span+1].position=layout.FlightPoint(span,hoverT);
        }

        void DrawPath(Transform root, Vector3[] points, StairLandingLayout layout)
        {
            var camera = owner.sceneCamera;
            Vector3 last = default;
            var color = GUI.color;
            var matrix = GUI.matrix;
            GUI.color = new Color(.3f, 1f, .8f, .9f);
            const int samplesPerSpan = 24;
            int samples = samplesPerSpan * ((points.Length - 1) / 3);
            for (int i = 1; i <= samples; i++)
            {
                int span = (i - 1) / samplesPerSpan;
                if ((i-1)%samplesPerSpan==0)
                    last=camera.WorldToScreenPoint(root.TransformPoint(layout?.FlightPoint(span,0) ?? points[3*span]));
                float t=(i-span*samplesPerSpan)/(float)samplesPerSpan;
                var point = layout?.FlightPoint(span,t) ?? BezierStairView.EvaluateSpan(points,span,t);
                var next = camera.WorldToScreenPoint(root.TransformPoint(point));
                if (last.z > 0f && next.z > 0f)
                {
                    var start = new Vector2(last.x, Screen.height - last.y);
                    var delta = new Vector2(next.x - last.x, last.y - next.y);
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, start);
                    GUI.DrawTexture(new Rect(start.x, start.y, delta.magnitude, 2f), Texture2D.whiteTexture);
                    GUI.matrix = matrix;
                }
                last = next;
            }
            GUI.color = color;
        }

        protected void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Editing || !owner.sceneCamera || !owner.SelectedObject) return;
            var root = owner.SelectedObject;
            var controls = previewControls ?? Points;
            var layout=root.GetComponent<BezierStairView>()?.Layout;
            DrawPath(root,controls,layout);
            if (selectingPath) return;
            if (!addingPoints && (!dragging || raisingEndpoint) && CanRaiseKnot)
                endpointHeight.Draw(owner.sceneCamera,root.TransformPoint(controls[index]),raisingEndpoint);
            if (!dragging && hoverSpan >= 0 && hoverSpan < Last / 3)
                CurveScreenHandles.Draw(owner.sceneCamera,root.TransformPoint(layout?.FlightPoint(hoverSpan,hoverT) ?? BezierStairView.EvaluateSpan(controls,hoverSpan,hoverT)),Color.white,9,true);
            if (!addingPoints && Knot >= 0)
            {
                int knot = 3 * Knot;
                if (knot < controls.Length)
                {
                    if (knot == controls.Length-1 && VisibleControl(knot-1)) DrawHandleLine(root, controls[knot], controls[knot-1]);
                    if (knot == 0 && VisibleControl(1)) DrawHandleLine(root, controls[knot], controls[knot+1]);
                }
            }
            for (int i = 0; i < controls.Length; i++)
            {
                if (!VisibleControl(i)) continue;
                var color = i == index ? new Color(1,.75f,.2f) : new Color(.3f,1,.8f);
                if (i % 3 != 0)
                    CurveScreenHandles.Draw(owner.sceneCamera,root.TransformPoint(controls[i]),color,6);
                else
                    CurveScreenHandles.DrawOnApproach(owner.sceneCamera,root.TransformPoint(controls[i]),color,10,i == index);
            }
        }

        void DrawHandleLine(Transform root, Vector3 knot, Vector3 handle)
        {
            var camera = owner.sceneCamera;
            var a = camera.WorldToScreenPoint(root.TransformPoint(knot));
            var b = camera.WorldToScreenPoint(root.TransformPoint(handle));
            if (a.z <= 0 || b.z <= 0) return;
            var start = new Vector2(a.x, Screen.height-a.y);
            var delta = new Vector2(b.x-a.x, a.y-b.y);
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.color = new Color(.3f,1f,.8f,.8f);
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
            GUI.DrawTexture(new Rect(start.x,start.y,delta.magnitude,1.5f),Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = color;
        }

        protected override int LastEndpointIndex => Last;
    }
}
