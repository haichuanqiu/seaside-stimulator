using UnityEngine;

namespace Tidelight
{
    public partial class IslandPlay
    {
        Texture2D cover;
        const int W=512,H=296;
        byte[] mask;
        // The island ground and grass batches share the same UV field.
        void PlantCover()
        {
            if(!cover)
            {
                cover=new Texture2D(W,H,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
                mask=new byte[W*H];
                var block=new MaterialPropertyBlock();
                foreach(var r in GameObject.Find("Island vegetation").GetComponentsInChildren<Renderer>(true))
                {
                    if(!r.name.StartsWith("Grass ")&&r.name!="Interior meadow")continue;
                    r.GetPropertyBlock(block);
                    block.SetTexture("_DensityMap",cover);
                    block.SetFloat("_Height",.56f);
                    block.SetFloat("_MinTuftHeight",.07f);
                    block.SetFloat("_Density",.62f);
                    r.SetPropertyBlock(block);
                }
            }
            System.Array.Clear(mask,0,mask.Length);
            foreach(var p in palms)Patch(p,4.8f);
            foreach(var p in data.plots)
                if(p.Plant && p.growth>0)Patch(p.position,(p.kind==Kind.Palm?7:3)*p.growth/4f);
            cover.SetPixelData(mask,0);
            cover.Apply(false);
        }
        void Patch(Vector3 pos,float radius)
        {
            int x=Mathf.RoundToInt(((pos.x+151)/203+.5f)*W);
            int y=Mathf.RoundToInt(((pos.z-17)/117+.5f)*H);
            int r=Mathf.CeilToInt(radius*W/203);
            for(int j=Mathf.Max(0,y-r);j<=Mathf.Min(y+r,H-1);j++)
                for(int i=Mathf.Max(0,x-r);i<=Mathf.Min(x+r,W-1);i++)
                {
                    float t=Mathf.Sqrt((i-x)*(i-x)+(j-y)*(j-y))/r;
                    float value=Mathf.Clamp01(1-t+.34f*(Mathf.PerlinNoise(i*.19f,j*.19f)-.5f));
                    mask[j*W+i]=(byte)Mathf.Max(mask[j*W+i],value*192);
                }
        }
    }
}
