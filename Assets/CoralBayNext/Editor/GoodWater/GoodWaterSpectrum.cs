using System;
using UnityEditor;
using UnityEngine;

namespace GoodWater.Editor
{
    /// <summary>Bakes a deterministic broad spectrum and its slope moments, including every mip level.</summary>
    public static class GoodWaterSpectrum
    {
        public const string Path = GoodWaterSetup.Folder + "/GoodWater Spectrum.asset";

        [MenuItem("Tools/Good Water/Rebuild filtered wave spectrum")]
        public static Texture2D Build()
        {
            const int size = 512, modeCount = 320;
            var random = new System.Random(81973);
            var sx = new float[size * size];
            var sy = new float[size * size];
            var sinX = new float[size];
            var cosX = new float[size];
            for (int mode = 0; mode < modeCount; mode++)
            {
                // Logarithmic bands, broad directional spread, random phase. Period is 32 metres.
                double angle = (random.NextDouble() - 0.5) * 2.4 + 0.35;
                double radius = Math.Exp(Math.Log(3) + random.NextDouble() * Math.Log(64.0 / 3));
                int kx = (int)Math.Round(Math.Cos(angle) * radius);
                int ky = (int)Math.Round(Math.Sin(angle) * radius);
                float length = Mathf.Sqrt(kx * kx + ky * ky);
                float amplitude = Mathf.Pow(length / 8f, -0.28f) * (0.5f + (float)random.NextDouble());
                float phase = (float)random.NextDouble() * Mathf.PI * 2;
                for (int x = 0; x < size; x++)
                {
                    float a = 2 * Mathf.PI * kx * x / size + phase;
                    sinX[x] = Mathf.Sin(a); cosX[x] = Mathf.Cos(a);
                }
                for (int y = 0; y < size; y++)
                {
                    float a = 2 * Mathf.PI * ky * y / size;
                    float sn = Mathf.Sin(a), cs = Mathf.Cos(a);
                    for (int x = 0; x < size; x++)
                    {
                        float wave = (cosX[x] * cs - sinX[x] * sn) * amplitude;
                        int i = y * size + x;
                        sx[i] += wave * kx / length;
                        sy[i] += wave * ky / length;
                    }
                }
            }
            double energy = 0;
            for (int i = 0; i < sx.Length; i++) energy += sx[i] * sx[i] + sy[i] * sy[i];
            float scale = 0.12f / Mathf.Sqrt((float)(energy / sx.Length));
            var pixels = new Color[sx.Length];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                float a = sx[i] * scale, b = sy[i] * scale;
                pixels[i] = new Color(a, b, a * a + b * b, Caustic(new Vector2(x, y) * (16f / size)));
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
            bool create = !texture;
            if (create) texture = new Texture2D(size, size, TextureFormat.RGBAHalf, true, true);
            else texture.Reinitialize(size, size, TextureFormat.RGBAHalf, true);
            texture.name = "GoodWater slope moments and caustics";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            // Average float data, not normalized normal vectors. B preserves subpixel slope energy.
            int width = size, mip = 0;
            while (true)
            {
                texture.SetPixels(pixels, mip++);
                if (width == 1) break;
                int next = width / 2;
                var filtered = new Color[next * next];
                for (int y = 0; y < next; y++) for (int x = 0; x < next; x++)
                {
                    int i = y * 2 * width + x * 2;
                    filtered[y * next + x] = (pixels[i] + pixels[i + 1] + pixels[i + width] + pixels[i + width + 1]) * 0.25f;
                }
                pixels = filtered; width = next;
            }
            texture.Apply(false, false);
            if (create) AssetDatabase.CreateAsset(texture, Path); else EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssets();
            return texture;
        }

        static float Hash(int x, int y)
        {
            uint n = unchecked((uint)(((x % 16 + 16) % 16) * 374761393 + ((y % 16 + 16) % 16) * 668265263));
            n = (n ^ (n >> 13)) * 1274126177u;
            return (n ^ (n >> 16)) / (float)uint.MaxValue;
        }

        static float Caustic(Vector2 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y);
            float first = 100, second = 100;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
            {
                var site = new Vector2(x + i + 0.12f + Hash(x + i, y + j) * 0.76f,
                    y + j + 0.12f + Hash(y + j + 7, x + i + 3) * 0.76f);
                float distance = (p - site).sqrMagnitude;
                if (distance < first) { second = first; first = distance; }
                else if (distance < second) second = distance;
            }
            float edge = Mathf.Sqrt(second) - Mathf.Sqrt(first);
            return Mathf.Exp(-edge * edge * 220);
        }
    }
}
