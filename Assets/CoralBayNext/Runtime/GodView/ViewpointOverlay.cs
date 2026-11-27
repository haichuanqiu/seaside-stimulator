using System;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class ViewpointOverlay : MonoBehaviour
    {
        [SerializeField] Button pin, close, go;
        [SerializeField] Image glyph;
        [SerializeField] Text title, hours, legend, closeLabel, goLabel;
        [SerializeField] GameObject details;
        [SerializeField] ViewpointRanges ranges;
        RectTransform layer, pinRect;
        Canvas rootCanvas;
        InspirationDefinition entry;
        internal GodViewMarker Target { get; private set; }

        internal void Bind(Action<InspirationDefinition> openPage)
        {
            layer = (RectTransform)transform;
            pinRect = (RectTransform)pin.transform;
            rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
            foreach (var label in new[] { title, hours, legend, closeLabel, goLabel }) label.font = IslandUIFont.Display;
            pin.onClick.AddListener(() => { Target.CloseOtherDetails(); SetDetails(!details.activeSelf); });
            close.onClick.AddListener(() => SetDetails(false));
            go.onClick.AddListener(() => { if (Target && entry) openPage(entry); });
            Show(null, null);
        }

        internal void Show(GodViewMarker target, InspirationDefinition page)
        {
            Target = target;
            entry = page;
            SetDetails(false);
            if (entry)
            {
                title.text = entry.title;
                glyph.sprite = entry.icon;
                hours.text = target.hours;
                legend.text = target.legend;
            }
            gameObject.SetActive(target && entry);
        }

        internal bool CloseDetails()
        {
            if (!isActiveAndEnabled || !details.activeSelf) return false;
            SetDetails(false);
            return true;
        }

        void SetDetails(bool show)
        {
            details.SetActive(show);
            ranges.gameObject.SetActive(show);
        }

        internal void Project(Camera sceneCamera)
        {
            if (!Target || !sceneCamera) { Show(null, null); return; }
            var uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            Vector3 pixel = sceneCamera.WorldToScreenPoint(Target.transform.position);
            bool visible = pixel.z >= sceneCamera.nearClipPlane && pixel.z <= sceneCamera.farClipPlane && sceneCamera.pixelRect.Contains(pixel);
            if (pin.gameObject.activeSelf != visible) pin.gameObject.SetActive(visible);
            if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, pixel, uiCamera, out var local))
                pinRect.localPosition = local;
            if (details.activeSelf) ranges.Project(Target, sceneCamera, uiCamera);
        }
    }
}
