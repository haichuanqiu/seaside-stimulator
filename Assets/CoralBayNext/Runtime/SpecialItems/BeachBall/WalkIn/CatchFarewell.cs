using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    internal sealed class CatchFarewell : MonoBehaviour
    {
        IslandResident speaker;
        IslandWalkPlayer walker;
        WalkPromptLayout layout;
        string caption;
        float expires;

        internal static void Show(IslandResident speaker, IslandWalkPlayer walker, Font font, string line)
        {
            // The last line must outlive the resident when the player leaves Walk In.
            var root = new GameObject("Beach ball farewell", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            var speech = root.AddComponent<CatchFarewell>();
            speech.speaker = speaker;
            speech.walker = walker;
            speech.expires = Time.unscaledTime + 4.5f;
            var paper = new GameObject("Resident reply", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            paper.rectTransform.SetParent(root.transform, false);
            paper.color = new Color32(25, 59, 60, 246);
            paper.raycastTarget = false;
            var text = new GameObject("Dialogue", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(paper.rectTransform, false);
            text.font = font;
            text.fontSize = 16;
            text.color = new Color32(255, 239, 206, 255);
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            speech.caption = line;
            speech.layout = new WalkPromptLayout(text);
            speech.LateUpdate();
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= expires) { Destroy(gameObject); return; }
            var camera = walker && walker.isActiveAndEnabled ? walker.ViewCamera : null;
            var area = WalkPromptLayout.VisibleArea(camera);
            layout.Fit(caption, area, 320);
            if (speaker && speaker.isActiveAndEnabled && camera)
            {
                var screen = camera.WorldToScreenPoint(speaker.MarkerPosition);
                if (screen.z > 0 && camera.pixelRect.Contains(screen))
                {
                    layout.Place(screen, Vector2.right * 10, area);
                    return;
                }
            }
            var anchor = new Vector2(area.center.x, area.yMin + area.height * .23f);
            layout.Place(anchor, Vector2.left * (layout.Width * .5f), area);
        }
    }
}
