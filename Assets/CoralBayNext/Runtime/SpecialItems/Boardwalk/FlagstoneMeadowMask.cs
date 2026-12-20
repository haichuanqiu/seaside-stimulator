using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Per-island overlay. Save data owns the road curves; the painted meadow stays intact.
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    internal sealed class FlagstoneMeadowMask : MonoBehaviour
    {
        const float TexelSize = .15f;
        const float Feather = .95f;
        // Keep just the texture filtering margin at the stone edge.
        static readonly int MaskId = Shader.PropertyToID("_FlagstoneMask");
        static readonly int MappingId = Shader.PropertyToID("_FlagstoneMaskMapping");
        readonly Dictionary<BoardwalkViewCurrent,Vector2[]> roads = new();
        readonly List<Renderer> meadow = new();

        Texture2D texture;
        Vector2 origin, step;
        RectInt dirty;

        bool initialized;

        void Initialize()
        {
            initialized = true;
            var bounds = new Bounds();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.sharedMaterial || !r.sharedMaterial.HasProperty(MaskId)) continue;
                if (meadow.Count == 0) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                meadow.Add(r);
            }
            if (meadow.Count == 0) return;
            bounds.Expand(2f);
            int w = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x/TexelSize),2,2048);
            int h = Mathf.Clamp(Mathf.CeilToInt(bounds.size.z/TexelSize),2,2048);
            origin = new Vector2(bounds.min.x,bounds.min.z);
            step = new Vector2(bounds.size.x/w,bounds.size.z/h);
            texture = new Texture2D(w,h,TextureFormat.R8,false,true)
                { name="Flagstone meadow exclusion", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear };
            var initial = texture.GetRawTextureData<byte>();
            for (int i=0;i<initial.Length;i++) initial[i]=0;
            texture.Apply(false);
            var block = new MaterialPropertyBlock();
            foreach (var r in meadow)
            {
                r.GetPropertyBlock(block);
                block.SetTexture(MaskId,texture);
                block.SetVector(MappingId,new Vector4(origin.x,origin.y,1f/bounds.size.x,1f/bounds.size.z));
                r.SetPropertyBlock(block);
            }
        }

        internal void SetRoad(BoardwalkViewCurrent owner, Vector2[] edges)
        {
            if (!initialized) Initialize();
            if (!texture) return;
            if (roads.TryGetValue(owner,out var previous)) Mark(previous);
            if (edges == null) roads.Remove(owner);
            else { roads[owner] = edges; Mark(edges); }
        }

        MeadowExclusion Overlay => new MeadowExclusion(texture,origin,step,Feather);

        void Mark(Vector2[] edges)
        {
            var lo=edges[0]; var hi=lo;
            foreach (var p in edges) { lo=Vector2.Min(lo,p); hi=Vector2.Max(hi,p); }
            var rect=Overlay.Pixels(lo,hi);
            if (rect.width==0 || rect.height==0) return;
            if (dirty.width==0) dirty=rect;
            else dirty.SetMinMax(Vector2Int.Min(dirty.min,rect.min),Vector2Int.Max(dirty.max,rect.max));
        }

        void LateUpdate()
        {
            if (!texture || dirty.width==0) return;
            var pixels=texture.GetRawTextureData<byte>();
            int stride=texture.width;
            for (int y=dirty.yMin;y<dirty.yMax;y++)
            for (int x=dirty.xMin;x<dirty.xMax;x++) pixels[y*stride+x]=0;
            var overlay=Overlay;
            foreach (var strip in roads.Values)
            for (int i=2;i<strip.Length;i+=2)
            {
                var a=strip[i-2]; var b=strip[i-1]; var c=strip[i+1]; var d=strip[i];
                overlay.Stamp(pixels,dirty,a,b,c,d);
            }
            texture.Apply(false);
            dirty=default;
        }

        void OnDestroy()
        {
            if (!texture) return;
            if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture);
        }
    }
}
