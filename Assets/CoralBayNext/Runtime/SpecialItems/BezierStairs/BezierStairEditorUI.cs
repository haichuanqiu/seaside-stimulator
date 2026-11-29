using System.Linq;
using System;
using System.Globalization;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairEditorUI : SpecialEditorUIView
    {
        public Button editPath, close, previous, next, insert, remove;
        public InputField x, y, z, width;
        public Text pointLabel;
        public GameObject pathPanel;

        static readonly string[] PointNames = { "起点", "起点切线", "终点切线", "终点" };
        IslandBuildingEditor owner;
        BezierStairHandler stairHandler;
        StairEdgeAnchor dragAnchor;
        Vector3[] resolved;
        int resolvedFrame = -1;
        Vector3[] Points
        {
            get
            {
                if (resolvedFrame != Time.frameCount)
                {
                    resolved = stairHandler.ResolvedPoints(Current, owner.Session.Document, owner.Anchors);
                    resolvedFrame = Time.frameCount;
                }
                return resolved;
            }
        }
        StairEdgeAnchor SelectedAnchor => index == 0 ? Current.startAnchor : index == 3 ? Current.endAnchor : null;
        string editingId;
        int index;
        bool dragging;
        readonly Vector3[] displayPoints = new Vector3[4];
        Plane dragPlane;
        Vector3 original, initialHit, preview;
        BezierStairNode Current => owner.Session?.Document.Find(editingId) as BezierStairNode;
        public bool Editing => editingId != null && Current != null;

        public override void Bind(IslandBuildingEditor editor, SpecialBuildingHandler handler)
        {
            owner = editor;
            stairHandler = (BezierStairHandler)handler;
            editPath.GetComponentInChildren<Text>(true).text = "编辑曲线";
            insert.gameObject.SetActive(false);
            remove.gameObject.SetActive(false);
            remove.GetComponentInChildren<Text>(true).text = "解除连接";
            remove.onClick.AddListener(() =>
            {
                if (Editing && SelectedAnchor != null) Commit(Points[index], Current.width, null, true);
            });
            pathPanel.SetActive(false);
            editPath.onClick.AddListener(() => SetEditing(true));
            close.onClick.AddListener(() => SetEditing(false));
            previous.onClick.AddListener(() => Select(index - 1));
            next.onClick.AddListener(() => Select(index + 1));
            foreach (var field in new[]{x,y,z,width})
                FieldCommit.Bind(field, () => Editing ? editingId + "/" + index : null, _ =>
            {
                if (!float.TryParse(field.text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !float.IsFinite(value))
                {
                    Select(index);
                    owner.status.text = "请输入有效的坐标或宽度。";
                    return;
                }
                var point = Points[index];
                float w = Current.width;
                if (field == x) point.x = value;
                else if (field == y) point.y = value;
                else if (field == z) point.z = value;
                else w = value;
                Commit(point,w);
            });
        }

        public override void SetSelected(bool selected)
        {
            editPath.gameObject.SetActive(selected);
            if (!selected) End();
            base.SetSelected(selected && !Editing);
        }

        public void SetEditing(bool value)
        {
            if (value)
            {
                if (!(owner.Session?.Document.Find(owner.SelectedId) is BezierStairNode)) return;
                editingId = owner.SelectedId;
                pathPanel.SetActive(true);
                Select(0);
            }
            else End();
            owner.RefreshSelection();
        }

        internal void End()
        {
            dragging = false;
            resolvedFrame = -1;
            editingId = null;
            pathPanel.SetActive(false);
        }

        void Select(int point)
        {
            if (!Editing) return;
            index = Mathf.Clamp(point, 0, 3);
            pointLabel.text = PointNames[index] + "  " + (index + 1) + " / 4";
            previous.interactable = index > 0;
            next.interactable = index < 3;
            remove.gameObject.SetActive(SelectedAnchor != null);
            x.interactable = y.interactable = z.interactable = SelectedAnchor == null;
            var p = Points[index];
            x.SetTextWithoutNotify(p.x.ToString("0.###", CultureInfo.InvariantCulture));
            y.SetTextWithoutNotify(p.y.ToString("0.###", CultureInfo.InvariantCulture));
            z.SetTextWithoutNotify(p.z.ToString("0.###", CultureInfo.InvariantCulture));
            width.SetTextWithoutNotify(Current.width.ToString("0.###", CultureInfo.InvariantCulture));
        }

        void Commit(Vector3 point, float newWidth, StairEdgeAnchor connection = null, bool updateAnchor = false)
        {
            if (!Editing) return;
            try
            {
                owner.Session.Execute("编辑楼梯曲线", doc =>
                {
                    var stair = (BezierStairNode)doc.Require(editingId);
                    stair.points = (Vector3[])Points.Clone();
                    if (index == 0 || index == 3)
                    {
                        int handle = index == 0 ? 1 : 2;
                        stair.points[handle] += point - stair.points[index];
                        if (updateAnchor)
                        {
                            if (index == 0) stair.startAnchor = connection;
                            else stair.endAnchor = connection;
                        }
                    }
                    stair.points[index] = point;
                    stair.width = newWidth;
                });
                resolvedFrame = -1;
                Select(index);
                owner.status.text = "楼梯曲线已更新，请保存布局。";
            }
            catch (InvalidOperationException exception) { owner.status.text = exception.Message; }
        }

        CurveScreenHandles.HeightDrag height;
        void Update()
        {
            if (!Editing || !owner.sceneCamera || !owner.SelectedObject) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (dragging) dragging = false;
                else SetEditing(false);
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pointer = mouse.position.ReadValue();
            var ray = owner.sceneCamera.ScreenPointToRay(pointer);
            var root = owner.SelectedObject;
            if (dragging)
            {
                bool endpoint = index == 0 || index == 3;
                var locked = SelectedAnchor;
                if (locked != null)
                {
                    var lockedEdge = stairHandler.Resolve(owner.Session.Document, owner.Anchors, locked);
                    float distanceSquared = float.PositiveInfinity;
                    if (lockedEdge != null && lockedEdge.TryPickAttachment(owner.sceneCamera, pointer, ref distanceSquared, out var lockedRange, out var station))
                    {
                        dragAnchor = locked.Copy();
                        dragAnchor.t = station;
                        preview = lockedEdge.WorldPoint(station);
                        owner.HighlightRailingEdge(lockedEdge, lockedRange);
                    }
                }
                else if (endpoint && !height.Active && owner.TryPickCurveEdge(pointer, null, 256f,
                    out var host, out var edge, out var range, out var t, attachment: true))
                {
                    dragAnchor = new StairEdgeAnchor { hostId = host.id, edgeKey = edge.Key, t = t };
                    preview = edge.WorldPoint(t);
                    owner.HighlightRailingEdge(edge, range);
                }
                else
                {
                    dragAnchor = null;
                    if (height.Active) preview = height.Position(original,pointer);
                    else if (dragPlane.Raycast(ray, out float distance))
                        preview = owner.AlignOnGround(original + ray.GetPoint(distance) - initialHit, editingId, false, Points.Where((_, i) => i != index).Select(root.TransformPoint));
                }
                if (mouse.leftButton.wasReleasedThisFrame)
                {
                    dragging = false;
                    if ((preview - original).sqrMagnitude > .0001f || (SelectedAnchor == null && dragAnchor != null))
                        Commit(root.InverseTransformPoint(preview), Current.width, dragAnchor, endpoint);
                }
                else if (!mouse.leftButton.isPressed) dragging = false;
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame ||
                (EventSystem.current && EventSystem.current.IsPointerOverGameObject())) return;
            int nearest = -1;
            float threshold = 24f;
            for (int i = 0; i < Points.Length; i++)
            {
                float distance = CurveScreenHandles.Distance(owner.sceneCamera, root.TransformPoint(Points[i]), pointer);
                if (distance >= threshold) continue;
                nearest = i;
                threshold = distance;
            }
            height = SelectedAnchor == null ? height : default;
            if (SelectedAnchor == null && height.Begin(owner.sceneCamera,root.TransformPoint(Points[index]),pointer)) nearest=index;
            if (nearest < 0) return;
            Select(nearest);
            dragAnchor = SelectedAnchor;
            original = preview = root.TransformPoint(Points[index]);
            dragPlane = new Plane(Vector3.up, original);
            dragging = dragPlane.Raycast(ray, out float hit) || height.Active;
            initialHit = ray.GetPoint(hit);
        }

        void DrawPath(Transform root)
        {
            var camera = owner.sceneCamera;
            var last = camera.WorldToScreenPoint(root.TransformPoint(displayPoints[0]));
            var color = GUI.color;
            var matrix = GUI.matrix;
            GUI.color = new Color(.3f, 1f, .8f, .9f);
            const int samples = 32;
            for (int i = 1; i <= samples; i++)
            {
                var point = BezierStairView.Evaluate(displayPoints, i / (float)samples);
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
            Array.Copy(Points, displayPoints, displayPoints.Length);
            var root = owner.SelectedObject;
            if (dragging)
            {
                var point = root.InverseTransformPoint(preview);
                if (index == 0 || index == 3)
                    displayPoints[index == 0 ? 1 : 2] += point - displayPoints[index];
                displayPoints[index] = point;
            }
            DrawPath(root);
            if (SelectedAnchor == null) height.Draw(owner.sceneCamera,dragging?preview:root.TransformPoint(Points[index]),dragging&&height.Active);
            for (int i = 0; i < Points.Length; i++)
            {
                var point = root.TransformPoint(displayPoints[i]);
                CurveScreenHandles.Draw(owner.sceneCamera, point, i == index ? new Color(1, .75f, .2f) : new Color(.3f, 1, .8f), 10);
            }
        }
    }
}
