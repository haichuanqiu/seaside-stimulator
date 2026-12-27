using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreMeadowController
    {
        readonly IslandPlay _owner;
        internal ShoreMeadowController(IslandPlay _owner) => this._owner = _owner;

        byte[] mask;
        // The island ground and grass batches share the same UV field.
        internal void PlantCover()
        {
            if(!_owner.cover)
            {
                _owner.cover=new Texture2D(IslandPlay.W,IslandPlay.H,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
                mask=new byte[IslandPlay.W*IslandPlay.H];
                var block=new MaterialPropertyBlock();
                foreach(var r in _owner.land.GetComponentsInChildren<Renderer>(true))
                {
                    if(!r.name.StartsWith("Grass ")&&r.name!="Interior meadow")continue;
                    r.GetPropertyBlock(block);
                    block.SetTexture("_DensityMap",_owner.cover);
                    block.SetFloat("_Height",.56f);
                    block.SetFloat("_MinTuftHeight",.07f);
                    block.SetFloat("_Density",.62f);
                    r.SetPropertyBlock(block);
                }
            }
            System.Array.Clear(mask,0,mask.Length);
            foreach(var p in _owner.palms)Patch(p,4.8f);
            foreach(var p in _owner.data.plots)
                if(p.Plant && p.growth>0)Patch(p.position,(p.kind==Kind.Palm?7:3)*p.growth/4f);
            _owner.cover.SetPixelData(mask,0);
            _owner.cover.Apply(false);
        }
        void Patch(Vector3 pos,float radius)
        {
            int x=Mathf.RoundToInt(((pos.x+151)/203+.5f)*IslandPlay.W);
            int y=Mathf.RoundToInt(((pos.z-17)/117+.5f)*IslandPlay.H);
            int r=Mathf.CeilToInt(radius*IslandPlay.W/203);
            for(int j=Mathf.Max(0,y-r);j<=Mathf.Min(y+r,IslandPlay.H-1);j++)
                for(int i=Mathf.Max(0,x-r);i<=Mathf.Min(x+r,IslandPlay.W-1);i++)
                {
                    float t=Mathf.Sqrt((i-x)*(i-x)+(j-y)*(j-y))/r;
                    float value=Mathf.Clamp01(1-t+.34f*(Mathf.PerlinNoise(i*.19f,j*.19f)-.5f));
                    mask[j*IslandPlay.W+i]=(byte)Mathf.Max(mask[j*IslandPlay.W+i],value*192);
                }
        }
    }
}
