#if UNITY_EDITOR
using UnityEngine;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // One periodic tile shared by the water, spray and rail wake. Red and
    // green store independent turbulent density fields, blue the cell walls,
    // alpha the distance to the nearest bubble. Mips filter small structures.
    static class FoamTile
    {
        static float Hash(int x,int y,int period,uint salt)
        {
            unchecked
            {
                uint v=(uint)((x+period*4)%period)*0x9e3779b9u
                      +(uint)((y+period*4)%period)*0x85ebca77u+salt;
                v^=v>>16; v*=0x7feb352du; v^=v>>15; v*=0x846ca68bu; v^=v>>16;
                return (v>>8)*(1f/16777216);
            }
        }
        static float Field(Vector2 uv,int freq,uint salt)
        {
            var p=uv*freq;
            int x=FloorToInt(p.x),y=FloorToInt(p.y);
            float u=SmoothStep(0,1,p.x-x),v=SmoothStep(0,1,p.y-y);
            float a=Lerp(Hash(x,y,freq,salt),Hash(x+1,y,freq,salt),u);
            float b=Lerp(Hash(x,y+1,freq,salt),Hash(x+1,y+1,freq,salt),u);
            return Lerp(a,b,v);
        }
        static float Fbm(Vector2 p,uint seed)
        {
            return Field(p,7,seed)*.37f+Field(p,15,seed+1)*.27f
                 + Field(p,31,seed+2)*.17f+Field(p,65,seed+3)*.10f
                 + Field(p,131,seed+4)*.06f+Field(p,251,seed+5)*.03f;
        }

        public static Texture2D Bake()
        {
            const int n=512,cells=25;
            var pixels=new Color32[n*n];
            for(int j=0;j<n;j++) for(int i=0;i<n;i++)
            {
                var p=new Vector2(i+.5f,j+.5f)/n;
                var shift=new Vector2(Fbm(p,37)-.5f,Fbm(p,71)-.5f);
                p+=shift*.078f;
                float density=Fbm(p,137), fine=Fbm(p*2,391);
                var a=p*cells;
                int x=FloorToInt(a.x),y=FloorToInt(a.y);
                float first=9,second=9;
                for(int yy=y-1;yy<=y+1;yy++)for(int xx=x-1;xx<=x+1;xx++)
                {
                    float dx=xx+.05f+.90f*Hash(xx,yy,cells,915)-a.x;
                    float dy=yy+.05f+.90f*Hash(xx,yy,cells,19)-a.y;
                    float d=dx*dx+dy*dy;
                    second=Min(second,Max(first,d));
                    first=Min(first,d);
                }
                float rim=1-SmoothStep(0,1,Clamp01((Sqrt(second)-Sqrt(first))*5.1f));
                pixels[j*n+i]=new Color(density,fine,rim,Clamp01(Sqrt(first)));
            }
            var result=new Texture2D(n,n,TextureFormat.RGBA32,true,true)
            {wrapMode=TextureWrapMode.Repeat, filterMode=FilterMode.Trilinear, anisoLevel=4};
            result.SetPixels32(pixels);result.Apply(true,false);
            return result;
        }
    }
}
#endif