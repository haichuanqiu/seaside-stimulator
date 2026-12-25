using UnityEngine;

namespace PearlWater
{
    public static class GoodWaterGrid
    {
        public static readonly float[] Axis = MakeAxis();

        static float[] MakeAxis()
        {
            const int inner=80, shoulder=32, outer=48, half=inner+shoulder+outer;
            var axis=new float[2*half+1];
            for(int i=0;i<axis.Length;i++)
            {
                int a=Mathf.Abs(i-half);
                float distance=a*0.58f;
                if(a>inner)
                {
                    int j=Mathf.Min(a-inner,shoulder);
                    distance=inner*0.58f+0.58f*j+0.011f*j*j;
                    if(a>inner+shoulder) distance*=Mathf.Pow(12000f/distance,(a-inner-shoulder)/(float)outer);
                }
                axis[i]=Mathf.Sign(i-half)*distance;
            }
            return axis;
        }
    }
}
