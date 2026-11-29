using UnityEditor;
using UnityEngine;

namespace GoodWater.Editor
{
    // One repeating 20 km patch. R stores a soft cloud boundary, G is seamless erosion noise.
    public static class GoodWaterCloudVolume
    {
        const int Width = 192, Height = 64;
        const float Tile = 20f, Ceiling = 5.6f;
        const string Path = GoodWaterSetup.Folder + "/Lagoon cumulus volume.asset";

        [MenuItem("Tools/Good Water/Rebuild cumulus volume")]
        public static void Build()
        {
            var field = new float[Width * Height * Width];
            System.Array.Fill(field, -1f);
            var random = new System.Random(18947);
            float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

            // Positions, footprint radii, rise, and downwind lean in kilometres.
            // Several updrafts feed the same southern base. Their crowns crest at different heights.
            Plume(field, -4.1f,-5.4f, 1.44f,1.10f,4.24f, .68f,-.26f);
            Plume(field, -4.73f,-5.03f, .87f,.73f,3.18f, .12f,-.43f);
            Plume(field, -3.99f,-4.82f, .65f,.58f,1.76f,-.20f, .08f);
            Plume(field, -3.1f,-5.1f, 1.18f, .81f,2.13f, .45f,-.24f);
            Plume(field, -5.6f,-6.0f, 1.68f, .92f,1.25f, .33f, .11f);
            Plume(field, -1.8f,-5.5f, 1.06f, .66f, .72f, .28f, .13f);
            Plume(field, -7.5f,  .1f, 1.09f, .73f, .88f, .22f,-.10f);
            // The eastern head and shallower apron straddle the sunrise direction.
            Plume(field,  7.1f, 4.9f, 1.35f,1.13f,3.05f,-.47f, .32f);
            Plume(field,  6.43f,4.57f, .72f, .80f,2.40f,-.36f,-.22f);
            Plume(field,  6.8f, 3.65f,1.58f, .88f,1.22f,-.39f, .18f);
            Plume(field,  7.6f, 2.5f, 1.05f, .56f, .64f, .31f,-.07f);

            const int cells = 23, layers = 7;
            var features = new Vector3[cells*layers*cells];
            for(int i=0; i<features.Length; i++)
                features[i]=new Vector3(Range(.12f,.88f),Range(.12f,.88f),Range(.12f,.88f));
            var pixels = new byte[field.Length*2];
            for(int z=0;z<Width;z++)
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++)
            {
                int i=x+Width*(y+Height*z);
                float u=(x+.5f)/Width, v=(y+.5f)/Height, w=(z+.5f)/Width;
                float edge=.56f*Noise(u,v,w,19,5)+.29f*Noise(u,v,w,41,10)+.15f*Noise(u,v,w,79,18);
                float baseHeight=.50f+.12f*Noise(u,v,w,9,1);
                // Cellular peaks put small round lobes on the boundary; value noise breaks up their spacing.
                float billow = CellularPeak(u,v,w,features,cells,layers);
                float relief = Mathf.SmoothStep(.36f,.88f,Mathf.InverseLerp(.6f,2.6f,v*Ceiling));
                float boundary=Mathf.Min(field[i]+(edge-.5f)*.57f+(billow-.48f)*relief,
                    (v*Ceiling-baseHeight-(edge-.5f)*.25f)*1.35f);
                // Entrained air penetrates a few broad folds. A thinner shoulder can transmit light
                // even where the projected silhouette is completely covered.
                float mixing=Noise(u,v,w,11,6)*.66f+Noise(u,v,w,23,10)*.34f;
                float clearFold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,.76f,mixing));
                boundary=Mathf.Min(boundary,.51f-.39f*clearFold);
                pixels[i*2]=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(.5f+boundary*1.10f));
                pixels[i*2+1]=(byte)Mathf.RoundToInt(255*Mathf.Clamp01(.57f*billow+.43f*edge));
            }
            var volume=AssetDatabase.LoadAssetAtPath<Texture3D>(Path);
            bool create=!volume;
            if(create) volume=new Texture3D(Width,Height,Width,TextureFormat.RG16,false);
            volume.name="Lagoon cumulus volume";
            volume.wrapMode=TextureWrapMode.Repeat;
            volume.wrapModeV=TextureWrapMode.Clamp;
            volume.filterMode=FilterMode.Bilinear;
            volume.SetPixelData(pixels,0);
            volume.Apply(false,false);
            if(create) AssetDatabase.CreateAsset(volume,Path);
            EditorUtility.SetDirty(volume);
            AssetDatabase.SaveAssetIfDirty(volume);
            BuildCloudSheets();
        }

        // Each channel stores optical thickness, including transparent holes. Both layers tile over 72 km.
        static void BuildCloudSheets()
        {
            const int size = 768;
            const string path = GoodWaterSetup.Folder + "/Lagoon layered cloud cover.asset";
            var pixels = new byte[2 * size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + .5f) / size - .5f, (y + .5f) / size - .5f) * 72f;
                float mid = Ribbon(p, -8,-12, 16,3.3f, .24f, 1.0f, false)
                          + Ribbon(p, 10,-17,  8,2.4f,-.22f, .53f, false)
                          + Ribbon(p, 18,  6, 13,4.1f,-.60f, .87f, false)
                          + Ribbon(p,-22, 14,  8,2.1f, .16f, .42f, false);
                float high = Ribbon(p,  7,-10, 17,3.9f, .95f, .90f, true)
                           + Ribbon(p,-12,  1, 10,2.1f, .60f, .56f, true)
                           + Ribbon(p, -3, 21, 18,5.0f, .78f, .95f, true);
                int i = 2 * (y * size + x);
                pixels[i] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(mid));
                pixels[i+1] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(high));
            }
            var sheets = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create = !sheets;
            if (create) sheets = new Texture2D(size,size,TextureFormat.RG16,true,true);
            sheets.name = "Lagoon layered cloud cover";
            sheets.wrapMode = TextureWrapMode.Repeat;
            sheets.filterMode = FilterMode.Trilinear;
            sheets.anisoLevel = 4;
            sheets.SetPixelData(pixels,0);
            sheets.Apply(true,false);
            if (create) AssetDatabase.CreateAsset(sheets,path);
            EditorUtility.SetDirty(sheets);
            AssetDatabase.SaveAssetIfDirty(sheets);
        }

        static float Ribbon(Vector2 p,float cx,float cz,float length,float width,float angle,float strength,bool wispy)
        {
            float dx = Mathf.Repeat(p.x - cx + 36,72) - 36;
            float dz = Mathf.Repeat(p.y - cz + 36,72) - 36;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            float along = dx*c + dz*s;
            if (Mathf.Abs(along) >= length * 1.2f) return 0;
            float across = dz*c - dx*s + width*.31f*Mathf.Sin(along*.23f+cx);
            float radius = along*along/(length*length) + across*across/(width*width);
            if (radius >= 1.45f) return 0;
            float u = along + 93f + cx, v = dz*c - dx*s + 71f + cz;
            float warp = SheetNoise(u*.28f,v*.32f)-.5f;
            float tu = u*(wispy ? .58f : .79f);
            float tv = (v+warp*.95f)*(wispy ? 1.06f : .91f);
            // Rotate octaves independently so a broad brush direction breaks up into small cloudlets.
            float grain = .42f*SheetNoise(tu,tv)
                        + .30f*SheetNoise(1.62f*tu+1.30f*tv,1.62f*tv-1.30f*tu)
                        + .18f*SheetNoise(3.82f*tu-1.61f*tv,3.82f*tv+1.61f*tu)
                        + .10f*SheetNoise(u*.42f,2.45f*(v+warp));
            float envelope = Mathf.Clamp01(1.32f-radius);
            float patches = SheetNoise(u*.33f+2,v*.36f);
            return strength*Mathf.Clamp01((grain-.4f)*1.75f+(patches-.42f)*.97f+.12f-(1-envelope)*.56f)*envelope;
        }

        static float SheetNoise(float px,float pz)
        {
            int x=Mathf.FloorToInt(px), z=Mathf.FloorToInt(pz);
            float fx=Mathf.SmoothStep(0,1,px-x), fz=Mathf.SmoothStep(0,1,pz-z);
            return Mathf.Lerp(Mathf.Lerp(Hash(x,17,z),Hash(x+1,17,z),fx),
                Mathf.Lerp(Hash(x,17,z+1),Hash(x+1,17,z+1),fx),fz);
        }

        static float CellularPeak(float u,float v,float w,Vector3[] features,int cells,int layers)
        {
            float x=u*cells,y=v*layers,z=w*cells;
            int ix=(int)x, iy=(int)y, iz=(int)z;
            var local=new Vector3(x-ix,y-iy,z-iz);
            float nearest=2f;
            for(int dz=-1;dz<=1;dz++)
            for(int dy=-1;dy<=1;dy++)
            for(int dx=-1;dx<=1;dx++)
            {
                int i=(ix+dx+cells)%cells+cells*((iy+dy+layers)%layers+layers*((iz+dz+cells)%cells));
                Vector3 delta=new Vector3(dx,dy,dz)+features[i]-local;
                nearest=Mathf.Min(nearest,delta.sqrMagnitude);
            }
            return Mathf.Clamp01(1.16f-Mathf.Sqrt(nearest)*1.25f);
        }

        // A continuously varying cross section, from a spreading foot through a leaning stem
        // into an expanding, overturning head. Large folds persist through several height slices.
        static void Plume(float[] field, float x, float z, float rx, float rz, float rise,
            float leanX, float leanZ)
        {
            const float floor = .47f;
            float reach = 2.0f * Mathf.Max(rx,rz) + Mathf.Abs(leanX) + Mathf.Abs(leanZ) + .5f;
            int minX = Mathf.FloorToInt((x - reach + Tile/2)*Width/Tile);
            int maxX = Mathf.CeilToInt((x + reach + Tile/2)*Width/Tile);
            int minZ = Mathf.FloorToInt((z - reach + Tile/2)*Width/Tile);
            int maxZ = Mathf.CeilToInt((z + reach + Tile/2)*Width/Tile);
            for (int iy=0; iy<Height; iy++)
            {
                float y = (iy+.5f)*Ceiling/Height;
                float h = (y-floor)/rise;
                if (h < -.25f || h > 1.18f) continue;
                float head = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,.79f,h));
                float foot = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.40f,h));
                float radius = .84f + .27f*foot + .17f*head;
                float cx = x + leanX*(h+.42f*head);
                float cz = z + leanZ*(h+.42f*head);
                // Elliptical top tapers continuously into its outer shoulder.
                float crownStart=Mathf.Lerp(.27f,.64f,Mathf.InverseLerp(.6f,3.9f,rise));
                float cap = Mathf.Max(0,(h-crownStart)/(1-crownStart));
                for (int iz=minZ; iz<=maxZ; iz++)
                for (int ix=minX; ix<=maxX; ix++)
                {
                    float wx=(ix+.5f)*Tile/Width-Tile/2, wz=(iz+.5f)*Tile/Width-Tile/2;
                    float dx=(wx-cx)/rx, dz=(wz-cz)/rz;
                    float foldX=SheetNoise(wx*1.12f+y*.43f,wz*.94f-y*.67f)-.5f;
                    float foldZ=SheetNoise(wz*1.37f+y*.73f+21,wx*.77f+y*.31f)-.5f;
                    dx += .61f*foldX; dz += .55f*foldZ;
                    float roll=SheetNoise(wx*1.86f+wz*.48f,y*1.72f-wz*1.21f)-.5f;
                    float d=(1-Mathf.Sqrt((dx*dx+dz*dz)/(radius*radius)+cap*cap))
                        *Mathf.Min(rx,rz) + roll*(.17f+.22f*head);
                    int i=(ix+Width)%Width+Width*(iy+Height*((iz+Width)%Width));
                    // Smooth union joins neighbouring rising columns at the foot.
                    float blend=Mathf.Max(0,.35f-Mathf.Abs(field[i]-d));
                    field[i]=Mathf.Max(field[i],d)+blend*blend/(4*.35f);
                }
            }
        }

        static float Noise(float u,float v,float w,int cells,int layers)
        {
            float px=u*cells, py=v*layers, pz=w*cells;
            int x=(int)px,y=(int)py,z=(int)pz;
            float a=Mathf.SmoothStep(0,1,px-x), b=Mathf.SmoothStep(0,1,py-y), c=Mathf.SmoothStep(0,1,pz-z);
            float Row(int yy,int zz) => Mathf.Lerp(Hash(x,yy%layers,zz%cells),Hash((x+1)%cells,yy%layers,zz%cells),a);
            return Mathf.Lerp(Mathf.Lerp(Row(y,z),Row(y+1,z),b),Mathf.Lerp(Row(y,z+1),Row(y+1,z+1),b),c);
        }

        static float Hash(int x,int y,int z)
        {
            unchecked
            {
                uint n=(uint)x*1973u+(uint)y*9277u+(uint)z*26699u+817u;
                n ^= n>>16; n*=0x7feb352du; n ^= n>>15; n*=0x846ca68bu;
                return ((n^(n>>16))&65535u)/65535f;
            }
        }
    }
}
