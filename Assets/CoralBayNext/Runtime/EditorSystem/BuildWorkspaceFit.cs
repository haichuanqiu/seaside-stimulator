using UnityEngine;

namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class BuildWorkspaceFit : MonoBehaviour
    {
        [SerializeField] Vector2 referenceSize = new Vector2(1200, 800);
        RectTransform workspace, canvasRect;

        void OnEnable()
        {
            workspace = (RectTransform)transform;
            canvasRect = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            Fit();
            Canvas.preWillRenderCanvases += Fit;
        }

        void OnDisable() => Canvas.preWillRenderCanvases -= Fit;

        void Fit()
        {
            var available = canvasRect.rect.size;
            if (available.x <= 0 || available.y <= 0) return;
            float scale = Mathf.Min(1f, Mathf.Min(available.x / Mathf.Max(1, referenceSize.x), available.y / Mathf.Max(1, referenceSize.y)));
            // The parent is a centered, fixed-size legacy page. Give edge anchors the full viewport.
            var size = available / scale;
            if ((workspace.sizeDelta - size).sqrMagnitude > .0001f) workspace.sizeDelta = size;
            if (!Mathf.Approximately(workspace.localScale.x, scale))
                workspace.localScale = Vector3.one * scale;
        }
    }
}
