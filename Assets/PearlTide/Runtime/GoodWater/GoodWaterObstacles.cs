using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlWater
{
    // Compute intersections in world space, including faces hidden from the viewing camera.
    // Track the viewed stretch of water so the same effect works offshore.
    internal sealed class GoodWaterObstacles
    {
        const int Size = 512;
        readonly CommandBuffer commands = new CommandBuffer { name = "GoodWater object waterlines" };
        Renderer[] candidates;
        readonly List<Renderer> nearby = new();
        Bounds searchArea;
        bool refreshArea;
        readonly Dictionary<Renderer,(int start,int count)> slotRanges = new();
        readonly List<int> solidSlots = new();
        readonly List<(Renderer renderer,int slot)> visibleSolids = new List<(Renderer,int)>();
        readonly List<Material> slots = new List<Material>();
        readonly Material material;
        readonly Mesh ocean;
        readonly int waterPass, solidPass, horizontalPass, verticalPass;
        RenderTexture height, winding, horizontal, distance;
        Vector4 region;
        int layers;
        double nextDiscovery, lastDraw = double.NegativeInfinity;

        public GoodWaterObstacles(MeshRenderer surface)
        {
            ocean = surface.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            material = new Material(surface.sharedMaterial) { hideFlags = HideFlags.HideAndDontSave };
            waterPass = material.FindPass("ObjectWaterHeight");
            solidPass = material.FindPass("ObjectCrossings");
            horizontalPass = material.FindPass("ObjectDistanceX");
            verticalPass = material.FindPass("ObjectDistanceZ");
        }

        static RenderTexture Target(string name, RenderTextureFormat format)
        {
            var rt = new RenderTexture(Size,Size,0,format,RenderTextureReadWrite.Linear) {
                name=name, filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Clamp,
                hideFlags=HideFlags.HideAndDontSave
            };
            rt.Create();
            return rt;
        }

        (int start,int count) GetSolidSlots(Renderer r)
        {
            if (slotRanges.TryGetValue(r, out var range)) return range;
            int start = solidSlots.Count;
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer skin) mesh = skin.sharedMesh;
            else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
            if (mesh)
            {
                r.GetSharedMaterials(slots);
                for (int i=0;i<Mathf.Min(mesh.subMeshCount,slots.Count);i++)
                {
                    var mat=slots[i];
                    if (mat && mat.renderQueue<=2500 && mat.FindPass("SandElevation")<0)
                        solidSlots.Add(i);
                }
            }
            range = (start, solidSlots.Count - start);
            slotRanges.Add(r, range);
            return range;
        }

        public void Update(Camera camera,MeshRenderer surface,MaterialPropertyBlock waves,double now,float budget)
        {
            if (!ocean || waterPass<0 || solidPass<0 || horizontalPass<0 || verticalPass<0)
            {
                waves.SetVector("_ObjectRegion",Vector4.zero);
                return;
            }
            if (!distance || !distance.IsCreated())
            {
                ReleaseTargets();
                height=Target("GoodWater local wave height",RenderTextureFormat.RHalf);
                winding=Target("GoodWater solid crossings",RenderTextureFormat.RGHalf);
                horizontal=Target("GoodWater horizontal distance",RenderTextureFormat.RHalf);
                distance=Target("GoodWater object waterlines",RenderTextureFormat.RHalf);
                lastDraw=double.NegativeInfinity;
            }
            if (now>=nextDiscovery || now<lastDraw)
            {
                candidates = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                refreshArea = true;
                slotRanges.Clear();
                solidSlots.Clear();
                nextDiscovery=now+0.65;
            }
            var eye=camera.transform.position;
            var direction=camera.transform.forward;
            float elevation=eye.y-surface.transform.position.y;
            float span=Mathf.Clamp(42+Mathf.Abs(elevation)*1.1f,42,150);
            float look=Mathf.Clamp(elevation/Mathf.Max(.05f,-direction.y),0,span*.43f);
            float texel=span/Size;
            var focus=eye+direction*look;
            var next=new Vector4(Mathf.Round(focus.x/texel)*texel,Mathf.Round(focus.z/texel)*texel,1/span,texel);
            bool moved=Mathf.Abs(next.x-region.x)>span*.025f || Mathf.Abs(next.y-region.y)>span*.025f
                || Mathf.Abs(next.w-region.w)>texel*.04f;
            if (moved || layers!=camera.cullingMask || now<lastDraw || now-lastDraw>=1.0/(24.0*budget))
            {
                region=next;
                layers=camera.cullingMask;
                lastDraw=now;
                var bounds=new Bounds(new Vector3(region.x,surface.transform.position.y,region.y),new Vector3(span,4,span));
                visibleSolids.Clear();
                var scene = surface.gameObject.scene;
                // Keep a padded working set between discovery passes. A camera
                // jump or a change of scale refreshes it before drawing.
                if (refreshArea || !searchArea.Contains(bounds.min) || !searchArea.Contains(bounds.max))
                {
                    searchArea = bounds;
                    searchArea.Expand(40f);
                    nearby.Clear();
                    foreach (var r in candidates)
                        if (r && (r is MeshRenderer || r is SkinnedMeshRenderer) && searchArea.Intersects(r.bounds))
                            nearby.Add(r);
                    refreshArea = false;
                }
                foreach (var r in nearby)
                {
                    if (!r || !bounds.Intersects(r.bounds) || r == surface || !r.enabled || r.forceRenderingOff) continue;
                    var go = r.gameObject;
                    if (!go.activeInHierarchy || go.scene != scene || (layers & (1 << go.layer)) == 0) continue;
                    var range = GetSolidSlots(r);
                    for (int i = 0; i < range.count; i++)
                        visibleSolids.Add((r, solidSlots[range.start + i]));
                }
                if (visibleSolids.Count==0)
                {
                    waves.SetVector("_ObjectRegion",Vector4.zero);
                    return;
                }
                waves.SetVector("_ObjectRegion",region);
                material.SetVector("_ObjectRegion",region);
                material.SetTexture("_ObjectWaveHeight",height);
                material.SetTexture("_Crossings",winding);
                material.SetTexture("_HorizontalDistance",horizontal);
                commands.Clear();
                commands.SetRenderTarget(height);
                commands.ClearRenderTarget(false,true,new Color(surface.transform.position.y,0,0,0));
                commands.DrawMesh(ocean,surface.localToWorldMatrix,material,0,waterPass,waves);
                commands.SetRenderTarget(winding);
                commands.ClearRenderTarget(false,true,Color.clear);
                foreach (var item in visibleSolids)
                    commands.DrawRenderer(item.renderer,material,item.slot,solidPass);
                commands.SetRenderTarget(horizontal);
                commands.DrawProcedural(Matrix4x4.identity,material,horizontalPass,MeshTopology.Triangles,3);
                commands.SetRenderTarget(distance);
                commands.DrawProcedural(Matrix4x4.identity,material,verticalPass,MeshTopology.Triangles,3);
                Graphics.ExecuteCommandBuffer(commands);
            }
            waves.SetVector("_ObjectRegion",visibleSolids.Count>0 ? region : Vector4.zero);
            waves.SetTexture("_ObjectDistance",distance);
        }

        void ReleaseTargets()
        {
            foreach (var rt in new[]{height,winding,horizontal,distance})
                if (rt) { rt.Release(); Destroy(rt); }
        }

        static void Destroy(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }

        public void Release()
        {
            commands.Release();
            ReleaseTargets();
            Destroy(material);
        }
    }
}
