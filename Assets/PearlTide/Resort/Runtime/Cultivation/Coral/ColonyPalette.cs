using UnityEngine;

namespace PearlResort
{
    // A site is one connected growth form. Its pigment is constant across
    // every plate, branch and polyp. Alpha below 230 belongs to the substrate.
    public readonly struct ColonyPalette
    {
        public const int FirstSite=240;
        static readonly int[] Order={3,1,0,2};
        static readonly Vector4[] Tissue={
            new(.61f,.166f,.126f,1), new(.324f,.173f,.394f,1),
            new(.69f,.395f,.112f,1), new(.064f,.365f,.296f,1)
        };
        readonly int mask,offset;
        public readonly int count;
        public ColonyPalette(Reef reef)
        {
            mask=ReefStack.Mask(reef);count=0;
            foreach(int id in Order)if((mask&(1<<id))!=0)count++;
            offset=count>0?(reef.seed&int.MaxValue)%count:0;
        }
        public int Dye(int site)
        {
            int index=(offset+site)%Mathf.Max(1,count);
            foreach(int id in Order)
                if((mask&(1<<id))!=0&&index--==0)return id;
            return 0;
        }
        public Vector4 Pigment(int site)=>Tissue[Dye(site)];
        public void Apply(MaterialPropertyBlock block)
        {
            block.SetVector("_Colony0",Pigment(0));
            block.SetVector("_Colony1",Pigment(1));
            block.SetVector("_Colony2",Pigment(2));
            block.SetVector("_Colony3",Pigment(3));
            block.SetFloat("_Pigments",Mathf.Max(1,count));
        }
    }
}
