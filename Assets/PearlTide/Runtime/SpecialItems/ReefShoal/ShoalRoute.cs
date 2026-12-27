using UnityEngine;

namespace PearlTide.Presentation
{
    // A short shared history lets the tail of the school follow the leader
    // through the same water, without steering straight through a pier.
    internal sealed class ShoalRoute
    {
        readonly ShoalWater water;
        readonly System.Random rng;
        readonly Vector3[] history=new Vector3[8];
        int current,previous=-1,head;
        float t;
        public ShoalRoute(ShoalWater water,int seed)
        {
            this.water=water;
            rng=new System.Random(seed);
            current=water.Start;
            for(int i=0;i<history.Length;i++)Step();
        }
        void Step()
        {
            head=(head+1)%history.Length;
            history[head]=water.At(current);
            int next=water.Next(current,previous,rng);
            previous=current;
            current=next;
        }
        public void Move(float seconds)
        {
            t+=seconds;
            while(t>=1){t-=1;Step();}
        }
        public Vector3 Fish(int member,float clock,out Vector3 forward)
        {
            float phase=member*2.4f;
            var offset=new Vector3(.157f*Mathf.Sin(clock*.63f+phase),.085f*Mathf.Sin(clock*1.53f+phase),
                .135f*Mathf.Cos(clock*.63f+phase));
            return Sample(member*.53f,out forward)+offset;
        }

        Vector3 Sample(float delay,out Vector3 forward)
        {
            float f=t-delay;
            int shift=Mathf.FloorToInt(f);
            f-=shift;
            int i=(head+shift+history.Length)%history.Length;
            Vector3 a=history[(i+6)%8],b=history[(i+7)%8],c=history[i];
            // The two face midpoints and control point all belong to b's
            // certified cube. The convex hull property keeps the curve inside.
            var start=(a+b)*.5f;
            var end=(b+c)*.5f;
            var p=Vector3.Lerp(start,b,f);
            var q=Vector3.Lerp(b,end,f);
            forward=q-p;
            return Vector3.Lerp(p,q,f);
        }
    }
}
