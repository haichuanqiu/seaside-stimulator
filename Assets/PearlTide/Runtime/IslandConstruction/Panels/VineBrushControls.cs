using UnityEngine;

namespace PearlTide.Presentation
{
    // The controls themselves are part of the existing port canvas.
    internal sealed class VineBrushControls
    {
        float visibleSize = -1;
        int visibleStrength = -1;
        internal void Present(PortView view, bool visible, float radius, int strength)
        {
            if(!view || !view.vineBrushSize)return;
            var label=view.vineBrushSize;
            var bar=(RectTransform)label.transform.parent;
            bar.gameObject.SetActive(visible);
            if(!visible || !view.vineRadius || !view.vineStrength)return;
            bool compact=((RectTransform)bar.parent).rect.width<1320;
            if(compact!=compactBrush || visibleSize<0)
            {
                compactBrush=compact;
                bar.anchoredPosition=new Vector2(compact?-266:-409,0);
                label.rectTransform.anchoredPosition=compact?new Vector2(-88,16):new Vector2(-272,0);
                view.vineBrushStrength.rectTransform.anchoredPosition=compact?new Vector2(-88,-16):new Vector2(76,0);
                ((RectTransform)view.vineRadius.transform).anchoredPosition=compact?new Vector2(67,16):new Vector2(-104,0);
                ((RectTransform)view.vineStrength.transform).anchoredPosition=compact?new Vector2(67,-16):new Vector2(231,0);
            }
            if(visibleSize==radius && visibleStrength==strength)return;
            visibleSize=radius;visibleStrength=strength;
            label.text=$"半径  {radius:0.00} m";
            view.vineBrushStrength.text=$"浓度  {strength}%";
            view.vineRadius.SetValueWithoutNotify(radius);
            view.vineStrength.SetValueWithoutNotify(strength);
        }
        bool compactBrush;
    }
}
