using System;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairPathTool : CurvePathTool
    {
        internal BezierStairHandler handler;
        int revision, resolvedFrame = -1, hoverSpan = -1;
        float hoverT;
        bool inserting;
        Vector3[] resolved, dragStart, previewControls;
        Vector3 original, preview, initialHit;
        Plane dragPlane;
        StairEdgeAnchor dragAnchor;

        BezierStairNode Current => owner.Session?.Document.Find(editingId) as BezierStairNode;
        bool Editing => IsEditing && Current != null;
        int Last => (Current.path.Points.Count - 1) * 3;
        int Knot => index < 0 ? -1 : (index + 1) / 3;
        bool VisibleControl(int i) => i % 3 == 0 || (i == 1 && Knot == 0) || (i == Last-1 && Knot == Last/3);
        StairEdgeAnchor AnchorAt(int i) => i == 0 ? Current.startAnchor : i == Last ? Current.endAnchor : null;
        Vector3[] Points
        {
            get
            {
                if (resolvedFrame != Time.frameCount)
                {
                    resolved = handler.ResolvedPoints(Current,owner.Session.Document,owner.Anchors);
                    resolvedFrame = Time.frameCount;
                }
                return resolved;
            }
        }

        internal override string EditHint => "拖节点 · 路中插点 · 端点吸附";

        protected override void SelectionChanged() => resolvedFrame = hoverSpan = -1;

        protected override float Adjustment => Current.width;
        protected override Vector2 AdjustmentRange => new Vector2(.25f,20f);
        protected override void ApplyAdjustment(BuildingDocument document,string id,float value) =>
            ((BezierStairNode)document.Require(id)).width = value;
        protected override void PreviewAdjustment(float value) => ShowPreview(Points,value);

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
            view.adjustmentCaption.text = "所选路径宽度";
            Present(selected ? Knot : -1,Current.path.Points.Count,bound);


        }

        void ShowPreview(Vector3[] controls,float width)
        {
            if (owner.SelectedObject && owner.SelectedId == editingId)
                handler.PreviewGeometry(Current,owner.SelectedObject.gameObject,controls,width);
        }

        protected override void CancelGesture()
        {
            CancelWidthAdjustment();
            bool restore = dragging;
            dragging = inserting = false;
            previewControls = dragStart = null;
            if (restore && Editing) ShowPreview(Points,Current.width);
        }

        protected override void RemovePoint()
        {
            if (!CanUsePathActions || index < 0 || Last <= 3) return;
            int knot = Knot;
            owner.Session.Execute("删除楼梯节点",doc =>
            {
                var stair = (BezierStairNode)doc.Require(editingId);
                if (knot == 0) stair.startAnchor = null;
                if (knot == stair.path.Points.Count-1) stair.endAnchor = null;
                stair.path.Points.RemoveAt(knot);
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
            owner.Session.Execute("解除楼梯节点绑定",doc =>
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

        void FindInsertion(Transform root, Vector2 pointer, bool onTread)
        {
            hoverSpan = -1;
            var camera = owner.sceneCamera;
            var controls = Points;
            for (int i = 0; i < controls.Length; i++)
                if (!addingPoints && VisibleControl(i) && CurveScreenHandles.Distance(camera,root.TransformPoint(controls[i]),pointer) < 14f) return;

            const int samples = 24;
            float best = onTread ? float.PositiveInfinity : 12f * 12f;
            for (int span = 0; span < Last / 3; span++)
            {
                var previous = camera.WorldToScreenPoint(root.TransformPoint(controls[3 * span]));
                for (int j = 1; j <= samples; j++)
                {
                    var local = BezierStairView.EvaluateSpan(controls,span,j / (float)samples);
                    var nextPoint = camera.WorldToScreenPoint(root.TransformPoint(local));
                    Vector2 delta = (Vector2)(nextPoint - previous);
                    if (previous.z > 0 && nextPoint.z > 0 && delta.sqrMagnitude > .001f)
                    {
                        float u = Mathf.Clamp01(Vector2.Dot(pointer - (Vector2)previous,delta) / delta.sqrMagnitude);
                        float distance = (pointer - ((Vector2)previous + u * delta)).sqrMagnitude;
                        if (distance < best && j - 1 + u > .001f && j - 1 + u < samples - .001f)
                        {
                            best = distance;
                            hoverSpan = span;
                            hoverT = (j - 1 + u) / samples;
                        }
                    }
                    previous = nextPoint;
                }
            }
        }

        protected override void BeforeInput()
        {
            if (revision != owner.Session.Revision) Refresh();
        }
        protected override void EditPath(Mouse mouse, Vector2 pointer, Ray ray, bool overUI)
        {
            var root = owner.SelectedObject;
            if (dragging)
            {
                UpdateDrag(root,pointer,ray);
                if (mouse.leftButton.wasReleasedThisFrame) FinishDrag();
                else if (!mouse.leftButton.isPressed) { CancelGesture(); Refresh(); }
                return;
            }
            hoverSpan = -1;
            if (overUI) return;
            var hitPath = owner.PickCurvePath(ray,out _);
            FindInsertion(root,pointer,hitPath?.id == editingId);
            if (!mouse.leftButton.wasPressedThisFrame) return;
            int nearest = -1;
            float threshold = 24f;
            if (!addingPoints)
            {
                for (int i = 0; i < Points.Length; i++)
                {
                    if (!VisibleControl(i)) continue;
                    float distance = CurveScreenHandles.Distance(owner.sceneCamera,root.TransformPoint(Points[i]),pointer);
                    if (distance < threshold) { nearest = i; threshold = distance; }
                }
            }
            if (nearest < 0 && hitPath != null && hitPath.id != editingId)
            {
                owner.SelectNode(hitPath.id);
                return;
            }
            if (hoverSpan >= 0 && (addingPoints || threshold > 14f))
            {
                var path = (RibbonBezierPath)Current.path.Copy();
                path.SetControlPoints(Points);
                path.SplitSpan(hoverSpan,hoverT);
                dragStart = path.GetControlPoints();
                BezierStairNode.SimplifyControls(dragStart);
                nearest = 3 * (hoverSpan+1);
                inserting = true;
            }
            else if (nearest >= 0) dragStart = Points;
            else { index = -1; Refresh(); return; }
            index = nearest;
            previewControls = (Vector3[])dragStart.Clone();
            dragAnchor = inserting ? null : AnchorAt(index);
            original = preview = root.TransformPoint(dragStart[index]);
            dragPlane = new Plane(Vector3.up,original);
            dragging = dragPlane.Raycast(ray,out float hitDistance);
            initialHit = ray.GetPoint(hitDistance);
            if (!dragging) { inserting = false; previewControls = dragStart = null; }
            hoverSpan = -1;
            Refresh();
        }

        void UpdateDrag(Transform root,Vector2 pointer,Ray ray)
        {
            bool endpoint = index == 0 || index == dragStart.Length - 1;
            var locked = inserting ? null : AnchorAt(index);
            if (locked != null)
            {
                var edge = handler.Resolve(owner.Session.Document,owner.Anchors,locked);
                float distance = float.PositiveInfinity;
                if (edge != null && edge.TryPickAttachment(owner.sceneCamera,pointer,ref distance,out var range,out var station))
                {
                    dragAnchor = locked.Copy();
                    dragAnchor.t = station;
                    preview = edge.WorldPoint(station);
                    owner.HighlightRailingEdge(edge,range);
                }
            }
            else if (endpoint && owner.TryPickCurveEdge(pointer,null,256f,out var host,
                out var edge,out var range,out var station,attachment:true))
            {
                dragAnchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = station };
                preview = edge.WorldPoint(station);
                owner.HighlightRailingEdge(edge,range);
            }
            else
            {
                dragAnchor = null;
                if (dragPlane.Raycast(ray,out float distance))
                    preview = owner.AlignOnGround(original + ray.GetPoint(distance) - initialHit,editingId,false,
                        dragStart.Where((_,i)=>i != index).Select(root.TransformPoint));
            }
            var local = root.InverseTransformPoint(preview);
            if ((local-previewControls[index]).sqrMagnitude < .0000001f) return;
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
            BezierStairNode.SimplifyControls(previewControls);
            ShowPreview(previewControls,Current.width);
        }

        void FinishDrag()
        {
            bool insert = inserting;
            var controls = previewControls;
            var anchor = dragAnchor;
            bool moved = (preview-original).sqrMagnitude > .000001f;
            dragging = inserting = false;
            previewControls = dragStart = null;
            try
            {
                if (insert || moved || (AnchorAt(index) == null && anchor != null))
                {
                    owner.Session.Execute(insert ? "插入楼梯节点" : "移动楼梯节点",doc =>
                    {
                        var stair = (BezierStairNode)doc.Require(editingId);
                        stair.path.SetControlPoints(controls);
                        if (index == 0) stair.startAnchor = anchor;
                        if (index == controls.Length-1) stair.endAnchor = anchor;
                    });
                }
            }
            catch (InvalidOperationException error) { owner.status.text = error.Message; }
            resolvedFrame = -1;
            ShowPreview(Points,Current.width);
            Refresh();
        }

        void DrawPath(Transform root, Vector3[] points)
        {
            var camera = owner.sceneCamera;
            var last = camera.WorldToScreenPoint(root.TransformPoint(points[0]));
            var color = GUI.color;
            var matrix = GUI.matrix;
            GUI.color = new Color(.3f, 1f, .8f, .9f);
            const int samplesPerSpan = 24;
            int samples = samplesPerSpan * ((points.Length - 1) / 3);
            for (int i = 1; i <= samples; i++)
            {
                int span = (i - 1) / samplesPerSpan;
                var point = BezierStairView.EvaluateSpan(points, span, (i - span * samplesPerSpan) / (float)samplesPerSpan);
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

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Editing || !owner.sceneCamera || !owner.SelectedObject) return;
            var root = owner.SelectedObject;
            var controls = previewControls ?? Points;
            DrawPath(root,controls);
            if (selectingPath) return;
            if (!dragging && hoverSpan >= 0 && hoverSpan < Last / 3)
                CurveScreenHandles.Draw(owner.sceneCamera,root.TransformPoint(BezierStairView.EvaluateSpan(controls,hoverSpan,hoverT)),Color.white,9,true);
            if (!addingPoints && Knot >= 0)
            {
                int knot = 3 * Knot;
                if (knot < controls.Length)
                {
                    if (knot == controls.Length-1) DrawHandleLine(root, controls[knot], controls[knot-1]);
                    if (knot == 0) DrawHandleLine(root, controls[knot], controls[knot+1]);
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
        internal override string PathName => "楼梯";

        protected override int LastEndpointIndex => Last;
    }
}
