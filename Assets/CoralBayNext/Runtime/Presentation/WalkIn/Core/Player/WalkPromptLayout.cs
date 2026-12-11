using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // Screen-space overlay captions measured in canvas units and positioned in screen pixels.
    internal sealed class WalkPromptLayout
    {
        readonly Text label;
        readonly float horizontalPadding;
        readonly RectTransform panel;
        Vector2 lastLimit;
        float lastScale;
        string lastText;
        internal float Width => panel.rect.width;

        internal WalkPromptLayout(Text text, float left = 8, float right = 8)
        {
            label = text;
            horizontalPadding = left + right;
            panel = (RectTransform)text.transform.parent;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(left, 3);
            text.rectTransform.offsetMax = new Vector2(-right, -3);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Mathf.Min(12, text.fontSize);
            text.resizeTextForBestFit = true;
        }

        internal static Rect VisibleArea(Camera camera)
        {
            var viewport = camera ? camera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            var safe = Screen.safeArea;
            var area = Rect.MinMaxRect(Mathf.Max(viewport.xMin, safe.xMin), Mathf.Max(viewport.yMin, safe.yMin),
                Mathf.Min(viewport.xMax, safe.xMax), Mathf.Min(viewport.yMax, safe.yMax));
            if (area.width <= 0 || area.height <= 0) area = viewport;
            float inset = Mathf.Min(4, Mathf.Min(area.width, area.height) * .05f);
            return Rect.MinMaxRect(area.xMin + inset, area.yMin + inset, area.xMax - inset, area.yMax - inset);
        }

        internal void Fit(string caption, Rect area, float maxWidth)
        {
            float scale = label.canvas.scaleFactor;
            var limit = new Vector2(Mathf.Min(maxWidth, area.width / scale), area.height / scale);
            if (caption == lastText && limit == lastLimit && scale == lastScale) return;
            lastText = label.text = caption;
            lastLimit = limit;
            lastScale = scale;
            var settings = label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            var generator = label.cachedTextGeneratorForLayout;
            float units = label.pixelsPerUnit;
            float width = Mathf.Min(limit.x, Mathf.Ceil(generator.GetPreferredWidth(caption, settings) / units) + horizontalPadding + 2);
            settings.generationExtents = new Vector2(Mathf.Max(1, width - horizontalPadding), 0);
            float height = Mathf.Ceil(generator.GetPreferredHeight(caption, settings) / units) + 8;
            panel.sizeDelta = new Vector2(width, Mathf.Min(limit.y, Mathf.Max(30, height)));
        }

        internal Rect Place(Vector2 anchor, Vector2 offset, Rect area, List<Rect> occupied = null)
        {
            float scale = label.canvas.scaleFactor;
            Vector2 size = panel.rect.size * scale;
            offset *= scale;
            float left = anchor.x + offset.x;
            if (left + size.x > area.xMax) left = anchor.x - offset.x - size.x;
            var preferred = new Rect(left, anchor.y + offset.y - size.y * .5f, size.x, size.y);
            Rect best = preferred;
            float leastOverlap = float.PositiveInfinity, shortest = float.PositiveInfinity;
            void Consider(float x, float y)
            {
                var r = new Rect(Mathf.Clamp(x, area.xMin, area.xMax - size.x),
                    Mathf.Clamp(y, area.yMin, area.yMax - size.y), size.x, size.y);
                float overlap = 0;
                if (occupied != null)
                    foreach (var other in occupied)
                        overlap += Mathf.Max(0, Mathf.Min(r.xMax, other.xMax) - Mathf.Max(r.xMin, other.xMin)) *
                            Mathf.Max(0, Mathf.Min(r.yMax, other.yMax) - Mathf.Max(r.yMin, other.yMin));
                float distance = (r.position - preferred.position).sqrMagnitude;
                if (overlap > leastOverlap || (overlap == leastOverlap && distance >= shortest)) return;
                best = r;
                leastOverlap = overlap;
                shortest = distance;
            }
            Consider(preferred.x, preferred.y);
            if (leastOverlap > 0 && occupied != null)
                foreach (var other in occupied)
                {
                    Consider(preferred.x, other.yMax + 3);
                    Consider(preferred.x, other.yMin - size.y - 3);
                    Consider(other.xMax + 3, preferred.y);
                    Consider(other.xMin - size.x - 3, preferred.y);
                }
            var pivot = best.min + Vector2.Scale(panel.pivot, best.size);
            RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)panel.parent, pivot, null, out var pos);
            panel.position = pos;
            return best;
        }
    }
}
