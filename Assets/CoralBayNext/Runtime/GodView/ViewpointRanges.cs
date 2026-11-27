using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // Project the footprint into the HUD so both outlines stay legible over sand, water and vegetation.
    public sealed class ViewpointRanges : MaskableGraphic
    {
        const int Segments = 72;
        GodViewMarker site;
        Camera viewer, uiCamera;
        Matrix4x4 lastViewProjection, lastSite;
        Rect lastViewport;
        Vector3 lastBonusCenter;

        internal void Project(GodViewMarker target, Camera worldCamera, Camera canvasCamera)
        {
            var vp = worldCamera.projectionMatrix * worldCamera.worldToCameraMatrix;
            var bonusCenter = target.bonusArea ? target.bonusArea.transform.position : target.transform.position;
            if (site == target && viewer == worldCamera && uiCamera == canvasCamera && lastViewProjection == vp &&
                lastSite == target.transform.localToWorldMatrix && lastBonusCenter == bonusCenter && lastViewport == worldCamera.pixelRect) return;
            lastBonusCenter = bonusCenter;
            site = target;
            viewer = worldCamera;
            uiCamera = canvasCamera;
            lastViewProjection = vp;
            lastSite = target.transform.localToWorldMatrix;
            lastViewport = worldCamera.pixelRect;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!site || !viewer) return;
            var area = site.bonusArea;
            if (area) Ring(mesh, area.transform.position, Vector3.right * area.radius, Vector3.forward * area.radius, new Color32(108,230,215,255), true);
            if (site.viewingRadii.x > 0 && site.viewingRadii.y > 0) Ring(mesh, site.transform.position, site.transform.right * site.viewingRadii.x,
                site.transform.forward * site.viewingRadii.y, new Color32(255,203,116,255), false);
        }

        void Ring(VertexHelper mesh, Vector3 center, Vector3 widthAxis, Vector3 depthAxis, Color32 ink, bool dashed)
        {
            Vector2 previous = default;
            bool previousVisible = false;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * (2f * Mathf.PI / Segments);
                Vector3 world = center + widthAxis * Mathf.Cos(angle) + depthAxis * Mathf.Sin(angle);
                Vector3 screen = viewer.WorldToScreenPoint(world);
                bool visible = screen.z >= viewer.nearClipPlane && screen.z <= viewer.farClipPlane;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, uiCamera, out var point);
                if (visible && previousVisible && (!dashed || i % 3 != 0))
                {
                    var normal = Vector2.Perpendicular(point - previous).normalized;
                    Stroke(mesh, previous, point, normal * 2f, new Color32(14,49,53,190));
                    Stroke(mesh, previous, point, normal, ink);
                }
                previous = point;
                previousVisible = visible;
            }
        }

        static void Stroke(VertexHelper mesh, Vector2 from, Vector2 to, Vector2 offset, Color32 ink)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(from + offset, ink, Vector2.zero);
            mesh.AddVert(to + offset, ink, Vector2.zero);
            mesh.AddVert(to - offset, ink, Vector2.zero);
            mesh.AddVert(from - offset, ink, Vector2.zero);
            mesh.AddTriangle(start, start+1, start+2);
            mesh.AddTriangle(start, start+2, start+3);
        }
    }
}
