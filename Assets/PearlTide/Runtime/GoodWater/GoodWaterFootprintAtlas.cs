using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlWater
{
    // Only visited tiles occupy atlas space. A one-texel apron lets tracks cross
    // page boundaries with the same bilinear footprint on either side.
    internal sealed class GoodWaterFootprintAtlas
    {
        const int SlotsAcross = 8, Interior = 160, Pitch = Interior + 2;
        const int AtlasSize = SlotsAcross * Pitch;
        readonly Texture2D lookup;
        readonly byte[] pages;
        readonly int[] owners = new int[SlotsAcross * SlotsAcross];
        readonly double[] lastWrite = new double[SlotsAcross * SlotsAcross];
        readonly RenderTexture normals, water;
        RenderTexture disturbed, priorTile;
        readonly int disturb;
        readonly Vector2 origin;
        readonly float tileWidth;
        readonly MaterialPropertyBlock brush = new MaterialPropertyBlock();
        readonly Material material;
        readonly int imprint, wet, clear;
        readonly MeshRenderer receiver;
        readonly int materialSlot;
        readonly MaterialPropertyBlock display = new MaterialPropertyBlock();
        readonly CommandBuffer commands = new CommandBuffer { name = "Sand foot contact" };

        public static GoodWaterFootprintAtlas ForGround(Collider collider)
        {
            if (!(collider is MeshCollider ground) || !ground.TryGetComponent<MeshRenderer>(out var renderer) ||
                !renderer.TryGetComponent<MeshFilter>(out var filter) || !ground.sharedMesh || filter.sharedMesh != ground.sharedMesh)
                return null;
            var materials = renderer.sharedMaterials;
            for (int i=0;i<materials.Length && i<ground.sharedMesh.subMeshCount;i++)
                if (materials[i] && materials[i].FindPass("SandImprint") >= 0)
                    return new GoodWaterFootprintAtlas(renderer,i,materials[i]);
            return null;
        }

        GoodWaterFootprintAtlas(MeshRenderer renderer, int slot, Material material)
        {
            receiver = renderer;
            materialSlot = slot;
            this.material = material;
            imprint = material.FindPass("SandImprint");
            disturb = material.FindPass("DisplaceSand");
            wet = material.FindPass("TrackMoisture");
            clear = material.FindPass("ClearTrackTile");
            var bounds = renderer.bounds;
            origin = new Vector2(Mathf.Floor(bounds.min.x),Mathf.Floor(bounds.min.z));
            Vector2 span = new Vector2(bounds.max.x-origin.x,bounds.max.z-origin.y);
            tileWidth = Mathf.Max(4f, Mathf.Max(span.x, span.y) / SystemInfo.maxTextureSize);
            int nx = Mathf.Max(1, Mathf.CeilToInt(span.x / tileWidth));
            int nz = Mathf.Max(1, Mathf.CeilToInt(span.y / tileWidth));
            lookup = new Texture2D(nx, nz, TextureFormat.R8, false, true) {
                name = "Visited sand tiles", hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            pages = new byte[nx * nz];
            Array.Fill(owners, -1);
            normals = Target("Sand footprint slopes and time", RenderTextureFormat.ARGBFloat);
            water = Target("Foot moisture expiry", RenderTextureFormat.RGFloat);
        }

        static RenderTexture Target(string name, RenderTextureFormat format, int size = AtlasSize)
        {
            var rt = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) {
                name = name, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point
            };
            rt.Create();
            return rt;
        }

        public bool Valid => normals.IsCreated() && water.IsCreated();

        public void Display(float now, float lifetime, Vector2 dryTimes)
        {
            if (!receiver) return;
            receiver.GetPropertyBlock(display,materialSlot);
            display.SetFloat("_HasStepNormals",1);
            display.SetFloat("_FootprintTime",now);
            display.SetFloat("_FootprintLifetime",lifetime);
            display.SetVector("_TrackInvDryTime",new Vector4(1f/dryTimes.x,1f/dryTimes.y,0,0));
            display.SetTexture("_TrackTiles", lookup);
            display.SetTexture("_StepNormals", normals);
            display.SetTexture("_TrackMoisture", water);
            display.SetFloat("_HasDisturbedSand", disturbed ? 1 : 0);
            if (disturbed) display.SetTexture("_DisturbedSand", disturbed);
            display.SetVector("_TrackGrid", new Vector4(origin.x, origin.y, 1f / tileWidth, Interior));
            display.SetVector("_TrackLayout", new Vector4(lookup.width, lookup.height, SlotsAcross, Pitch));
            receiver.SetPropertyBlock(display,materialSlot);
        }

        public void Stamp(Vector3 point, float radius, float depth, float wetness, float now, Vector2 dryTimes, Vector2 heading, float side)
        {
            commands.Clear();
            bool granular = depth > 0 && disturb >= 0 && Shader.GetGlobalFloat("_PearlTideUltraQuality") > .5f;
            if (granular && !disturbed)
            {
                disturbed = Target("Trampled sand heights and exposure", RenderTextureFormat.ARGBFloat);
                priorTile = Target("Sand tile before contact", RenderTextureFormat.ARGBFloat, Pitch);
                commands.SetRenderTarget(disturbed);
                commands.ClearRenderTarget(false, true, Color.clear);
            }
            var centre = (new Vector2(point.x, point.z) - origin) / tileWidth;
            const float support = 4.35f;
            float r = radius / tileWidth, extent = r * (granular ? support : 1f) + 1f / Interior;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(centre.x - extent));
            int x1 = Mathf.Min(lookup.width - 1, Mathf.FloorToInt(centre.x + extent));
            int z0 = Mathf.Max(0, Mathf.FloorToInt(centre.y - extent));
            int z1 = Mathf.Min(lookup.height - 1, Mathf.FloorToInt(centre.y + extent));
            bool changed = false;
            brush.SetFloat("_FootprintTime", now);
            receiver.GetPropertyBlock(display,materialSlot);
            brush.SetFloat("_HasSandHistory",display.GetFloat("_HasSandHistory"));
            brush.SetVector("_ShoreRegion",display.GetVector("_ShoreRegion"));
            brush.SetTexture("_SandMoisture",display.GetTexture("_SandMoisture") ?? Texture2D.blackTexture);
            brush.SetVector("_FootWorldStamp",new Vector4(point.x,point.z,radius,0));
            brush.SetFloat("_FootMoisture",wetness);
            brush.SetVector("_TrackHeading", new Vector4(heading.x,heading.y,side,0));
            brush.SetFloat("_StepDepthRatio", depth / radius);
            brush.SetVector("_TrackWetDuration", new Vector4(wetness * dryTimes.x, wetness * wetness * dryTimes.y, 0, 0));
            for (int z=z0; z<=z1; z++)
            for (int x=x0; x<=x1; x++)
            {
                int page = z * lookup.width + x;
                int slot = pages[page] - 1;
                bool fresh = slot < 0;
                if (fresh)
                {
                    slot = Reserve(page);
                    changed = true;
                }
                lastWrite[slot] = now;
                Vector2 lo = new Vector2(slot % SlotsAcross, slot / SlotsAcross) / SlotsAcross;
                Vector2 hi = lo + Vector2.one / SlotsAcross;
                brush.SetVector("_TrackClip", new Vector4(lo.x, lo.y, hi.x, hi.y));
                if (fresh)
                {
                    brush.SetVector("_WetStamp", new Vector4((lo.x+hi.x)*.5f, (lo.y+hi.y)*.5f, .5f/SlotsAcross, .5f/SlotsAcross));
                    Draw(commands, normals, clear);
                    Draw(commands, water, clear);
                    if (disturbed) Draw(commands, disturbed, clear);
                }
                Vector2 uv = lo + (Vector2.one + (centre - new Vector2(x,z)) * Interior) / AtlasSize;
                float size = r * Interior / AtlasSize;
                if (granular)
                {
                    int sx = slot % SlotsAcross * Pitch, sy = slot / SlotsAcross * Pitch;
                    commands.CopyTexture(disturbed, 0, 0, sx, sy, Pitch, Pitch, priorTile, 0, 0, 0, 0);
                    brush.SetTexture("_PriorSandTile",priorTile);
                    brush.SetVector("_TilePixels",new Vector4(sx,sy,support,0));
                    brush.SetVector("_WetStamp",new Vector4(uv.x,uv.y,size*support,size*support));
                    Draw(commands,disturbed,disturb);
                }
                brush.SetVector("_WetStamp", new Vector4(uv.x, uv.y, size, size));
                if (depth > 0) Draw(commands, normals, imprint);
                if (wetness > 0) Draw(commands, water, wet);
            }
            if (changed)
            {
                lookup.SetPixelData(pages, 0);
                lookup.Apply(false);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        int Reserve(int page)
        {
            int slot = 0;
            for (int i=0; i<owners.Length; i++)
            {
                if (owners[i] < 0) { slot = i; break; }
                if (lastWrite[i] < lastWrite[slot]) slot = i;
            }
            if (owners[slot] >= 0) pages[owners[slot]] = 0;
            owners[slot] = page;
            pages[page] = (byte)(slot+1);
            return slot;
        }

        void Draw(CommandBuffer cmd, RenderTexture target, int pass)
        {
            cmd.SetRenderTarget(target);
            cmd.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 6, 1, brush);
        }

        public void Release()
        {
            if (receiver)
            {
                receiver.GetPropertyBlock(display,materialSlot);
                display.SetFloat("_HasStepNormals",0);
                display.SetFloat("_HasDisturbedSand",0);
                display.SetTexture("_DisturbedSand",Texture2D.blackTexture);
                display.SetTexture("_StepNormals",Texture2D.blackTexture);
                display.SetTexture("_TrackTiles",Texture2D.blackTexture);
                display.SetTexture("_TrackMoisture",Texture2D.blackTexture);
                receiver.SetPropertyBlock(display,materialSlot);
            }
            commands.Release();
            normals.Release();
            water.Release();
            if (disturbed) disturbed.Release();
            if (priorTile) priorTile.Release();
            foreach (var obj in new UnityEngine.Object[] { normals, water, lookup, disturbed, priorTile })
            {
                if (!obj) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(obj); else UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
