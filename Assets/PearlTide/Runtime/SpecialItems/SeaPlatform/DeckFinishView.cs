using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    [DisallowMultipleComponent]
    public sealed class DeckFinishView : MonoBehaviour, IBuildingItemViewPart
    {
        public HouseFinishCatalog finishes;
        Transform slab;
        Renderer face;
        Material original;
        float top;
        MaterialPropertyBlock paint;

        internal float Thickness => slab ? slab.localScale.y : 0;
        internal Renderer Surface => face;
        internal void PreviewThickness(float thickness)
        {
            // Keep the walk surface and every child anchor fixed. The cut mesh and collider share this transform.
            var size=slab.localScale;var center=slab.localPosition;
            size.y=thickness;
            center.y=top-size.y*.5f;
            slab.localScale=size;slab.localPosition=center;
        }

        public void ApplyItem(ItemNode item)
        {
            if(item.Get<PlatformPart>() is not PlatformPart deck)return;
            if(!slab)
            {
                slab=GetComponentInChildren<RuntimeCutSurface>(true).transform;
                face=slab.GetComponent<Renderer>();
                original=face.sharedMaterial;
                top=slab.localPosition.y+slab.localScale.y*.5f;
            }
            PreviewThickness(deck.thickness);
            var material=original;
            if(finishes && deck.finish!=null)
                foreach(var option in finishes.surfaces)
                    if(option.id==deck.finish && option.material){material=option.material;break;}
            face.sharedMaterial=material;
            paint??=new MaterialPropertyBlock();
            face.GetPropertyBlock(paint);
            Color color=ColorUtility.TryParseHtmlString("#"+deck.tint,out var tint)?tint:material.color;
            paint.SetColor("_BaseColor",color);paint.SetColor("_Color",color);
            face.SetPropertyBlock(paint);
        }
    }
}
