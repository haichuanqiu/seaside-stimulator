using UnityEngine;
using UnityEngine.Rendering;

namespace PearlWater
{
    // Forward-project sunlight from a dense, world-anchored grid onto the sand-height atlas.
    // Overlapping refracted triangles add their flux, including multiple paths at a fold.
    internal sealed class GoodWaterCaustics
    {
        const int TileSize = 32;
        readonly Mesh tile;
        readonly CommandBuffer commands = new CommandBuffer { name = "GoodWater refracted sunlight" };
        readonly RenderTexture lightMap, surfaceMap;
        public int Resolution => lightMap.width;

        readonly Mesh oceanMesh;
        float lastWaveTime = float.NegativeInfinity;
        Vector3 lastSun, lastOrigin;
        double nextUpdate;
        float lastFoam, lastScale, lastDetail;

        internal GoodWaterCaustics(Mesh oceanMesh, int resolution)
        {
            this.oceanMesh = oceanMesh;
            int divisions = Mathf.Clamp(resolution * 3 / 32, 48, 384);
            int row = divisions + 1;
            var vertices = new Vector3[row * row];
            var indices = new int[divisions * divisions * 6];
            for (int z = 0; z < row; z++)
            for (int x = 0; x < row; x++)
            {
                int v = z * row + x;
                vertices[v] = new Vector3(x, 0, z) * ((float)TileSize / divisions);
                if (x == divisions || z == divisions) continue;
                int i = (z * divisions + x) * 6;
                indices[i] = v; indices[i+1] = v+row; indices[i+2] = v+1;
                indices[i+3] = v+1; indices[i+4] = v+row; indices[i+5] = v+row+1;
            }
            tile = new Mesh { name = "GoodWater light beams", hideFlags = HideFlags.HideAndDontSave,
                indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices, triangles = indices };
            tile.UploadMeshData(true);
            surfaceMap = Map("GoodWater sunlight entry surface",resolution/2,false);
            lightMap = Map("GoodWater seabed irradiance",resolution,true);
        }

        static RenderTexture Map(string name, int size, bool irradiance)
        {
            var format = irradiance ? RenderTextureFormat.RHalf : RenderTextureFormat.ARGBHalf;
            return new RenderTexture(size,size,0,format,RenderTextureReadWrite.Linear) {
                name = name, hideFlags = HideFlags.HideAndDontSave,
                useMipMap = irradiance, autoGenerateMips = false,
                filterMode = irradiance ? FilterMode.Trilinear : FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        // Region contains the minimum XZ, inverse width in metres and output resolution.
        void DrawRegion(Material water, MaterialPropertyBlock waves, Vector3 origin, Vector4 region,
            int tiles, RenderTexture entry, RenderTexture output, int sourcePass, int pass)
        {
            if (!entry.IsCreated()) entry.Create();
            if (!output.IsCreated()) output.Create();
            waves.SetVector("_BeamRegion",region);
            commands.SetRenderTarget(entry);
            var center = new Vector3(Mathf.Floor(origin.x/2)*2,origin.y,Mathf.Floor((origin.z+32)/2)*2);
            commands.DrawMesh(oceanMesh,Matrix4x4.Translate(center),water,0,sourcePass,waves);
            commands.SetRenderTarget(output);
            commands.ClearRenderTarget(false,true,Color.clear);
            waves.SetTexture("_SunlightSurface",entry);
            float width = 1/(region.z*tiles);
            var scale = new Vector3(width/TileSize,1,width/TileSize);
            for (int z = 0; z < tiles; z++)
            for (int x = 0; x < tiles; x++)
            {
                var corner = new Vector3(region.x+x*width,origin.y,region.y+z*width);
                commands.DrawMesh(tile,Matrix4x4.TRS(corner,Quaternion.identity,scale),water,0,pass,waves);
            }
            commands.GenerateMips(output);
        }

        internal void Render(Material water, MaterialPropertyBlock waves, Vector3 origin, Vector3 sun, int sourcePass, int pass, int updatesPerSecond)
        {
            float t = waves.GetFloat("_GWTime");
            float foam = water.GetFloat("_FoamStrength"), scale = waves.GetFloat("_WaveScale"), detail = water.GetFloat("_DetailStrength");
            double now = Time.realtimeSinceStartupAsDouble;
            bool reset = !surfaceMap.IsCreated() || !lightMap.IsCreated() || origin != lastOrigin || (sun-lastSun).sqrMagnitude > .0001f;
            bool update = reset || now >= nextUpdate || t < lastWaveTime || Mathf.Abs(t-lastWaveTime) > 1 ||
                foam != lastFoam || scale != lastScale || detail != lastDetail;
            if (update)
            {
                commands.Clear();
                var region = new Vector4(origin.x-64,origin.z-32,1f/128,Resolution);
                DrawRegion(water,waves,origin,region,4,surfaceMap,lightMap,sourcePass,pass);
                Graphics.ExecuteCommandBuffer(commands);
                lastWaveTime = t;
                lastSun = sun;
                lastOrigin = origin;
                lastFoam = foam;
                lastScale = scale;
                lastDetail = detail;
                nextUpdate = now + 1.0/updatesPerSecond;
            }
            waves.SetTexture("_FocusedSun",lightMap);
            waves.SetFloat("_HasFocusedSun",1);
            waves.SetFloat("_FocusResolution",Resolution);
        }

        internal void Release()
        {
            commands.Release();
            foreach (var map in new[] { lightMap, surfaceMap })
            {
                if (!map) continue;
                map.Release();
                if (Application.isPlaying) Object.Destroy(map); else Object.DestroyImmediate(map);
            }
            if (Application.isPlaying) Object.Destroy(tile); else Object.DestroyImmediate(tile);
        }
    }
}
