using UnityEngine;
using UnityEngine.Rendering;
namespace CoralBayNext.Presentation
{
    // Uses the same per-renderer exterior coating as CoralAtelier's window glass.
    public sealed class GlassExteriorCoating:MonoBehaviour
    {
        [Range(0,1)] public float exteriorCoating=1;
        public Renderer[] glassRenderers;
        void Awake()=>Apply();
        public void Apply()
        {
            var properties=new MaterialPropertyBlock();
            foreach(var glass in glassRenderers)if(glass)
            {
                glass.GetPropertyBlock(properties);properties.SetFloat("_ExteriorCoating",exteriorCoating);glass.SetPropertyBlock(properties);
                glass.shadowCastingMode=ShadowCastingMode.Off;
            }
        }
    }
}
