using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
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

        public float HeaderInset { get; set; }
        internal RectTransform LeftDock;
        internal float DockFooter;

        public void Arrange()
        {
            var frame = (RectTransform)transform;
            var top = frame.rect.max - margin;
            top.y -= HeaderInset;
            rows.RemoveAll(entry => !entry.panel);
            if(LeftDock && LeftDock.gameObject.activeInHierarchy)
            {
                float height=0,width=1;
                foreach(var entry in rows)
                {
                    if(!entry.panel.gameObject.activeInHierarchy)continue;
                    height+=entry.panel.rect.height+spacing;
                    width=Mathf.Max(width,entry.panel.rect.width);
                }
                var rect=LeftDock.rect;
                float fit=Mathf.Min(1,(rect.width-12)/width);
                fit=Mathf.Min(fit,Mathf.Max(.1f,(rect.height-DockFooter-8)/Mathf.Max(1,height)));
                var next=rect.yMax-8;
                foreach(var entry in rows)
                {
                    var panel=entry.panel;
                    if(!panel.gameObject.activeInHierarchy)continue;
                    panel.localScale=new Vector3(fit,fit,1);
                    var corner=panel.TransformPoint(new Vector3(panel.rect.center.x,panel.rect.yMax));
                    panel.position+=LeftDock.TransformPoint(new Vector3(rect.center.x,next))-corner;
                    next-=(panel.rect.height+spacing)*fit;
                }
                return;
            }
            foreach (var entry in rows)
            {
                var panel = entry.panel;
                if (!panel.gameObject.activeInHierarchy) continue;
                if(entry.row!=BuildingPanelRow.Inspector && panel.localScale.x!=1f)
                    panel.localScale=Vector3.one;
                // Inspector height changes with the current tool. Fit it between
                // the last visible row and the native bottom command strip.
                if (entry.row==BuildingPanelRow.Inspector && HeaderInset>0)
                {
                    float usable=top.y-frame.rect.yMin-86;
                    float scale=Mathf.Clamp(usable/Mathf.Max(1,panel.rect.height),.68f,1f);
                    if (Mathf.Abs(panel.localScale.x-scale)>.0001f)
                        panel.localScale=new Vector3(scale,scale,1);
                }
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
