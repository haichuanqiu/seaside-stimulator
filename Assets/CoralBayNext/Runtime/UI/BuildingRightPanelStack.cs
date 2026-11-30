using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public enum BuildingPanelRow { Commands, Navigation, Inspector, Actions }

    // Panels keep their prefab owner for activation and disposal. The canvas owns their placement.
    [DisallowMultipleComponent]
    public sealed class BuildingRightPanelStack : MonoBehaviour
    {
        readonly List<(RectTransform panel, BuildingPanelRow row, int order)> rows = new();
        [SerializeField] Vector2 margin = new(28, 22);
        [SerializeField] float spacing = 12;

        public void Register(RectTransform panel, BuildingPanelRow row, int order = 0)
        {
            rows.RemoveAll(entry => !entry.panel || entry.panel == panel);
            int index = rows.FindIndex(entry => entry.row.CompareTo(row) > 0 || entry.row == row && entry.order > order);
            rows.Insert(index < 0 ? rows.Count : index, (panel,row,order));
        }

        void OnEnable() => Canvas.willRenderCanvases += Arrange;
        void OnDisable() => Canvas.willRenderCanvases -= Arrange;

        public void Arrange()
        {
            var frame = (RectTransform)transform;
            var top = frame.rect.max - margin;
            rows.RemoveAll(entry => !entry.panel);
            foreach (var entry in rows)
            {
                var panel = entry.panel;
                if (!panel.gameObject.activeInHierarchy) continue;
                var corner = frame.InverseTransformPoint(panel.TransformPoint(panel.rect.max));
                var offset = top - (Vector2)corner;
                if (offset.sqrMagnitude > .000001f)
                    panel.position += frame.TransformVector(offset);
                var bottom = frame.InverseTransformPoint(panel.TransformPoint(panel.rect.min));
                top.y = bottom.y - spacing;
            }
        }
    }
}
