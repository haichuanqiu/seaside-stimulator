using UnityEngine;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // Both the rider and the GPU address the same folded sheet by material
    // coordinate q. A vertical ray cannot distinguish the barrel from the lip.
    public static class SurfLine
    {
        public const float Speed = 3.65f, Start = -34.5f, Span = 45f;
        public const float Period = Span / Speed, Frequency = 2*PI/Period;
        public const float Sea = -.30f;
        const float LipImpactAge = 4.55f;

        public static float Crest(float x, float time) =>
            Start + Speed*time + .84f*Sin(.115f*x + Frequency*time)+.35f*Sin(.235f*x - 2*Frequency*time)-.035f*x;
        public static float Age(float x, float time)
        {
            float crest=Crest(x,time);
            float phase=Frequency*time;
            // Keep the rider on the same peeling section as BreakerSection.hlsl.
            float age=crest-(-20f+.49f*x+.98f*Sin(.14f*x)+.32f*Sin(.27f*x+phase));
            age=Lerp(age,14f,SmoothStep(0,1,InverseLerp(-2,8.4f,crest)));
            float shoulder=SmoothStep(0,1,InverseLerp(.5f,LipImpactAge,age))
                *(1-SmoothStep(0,1,InverseLerp(8.9f,16.5f,age)));
            return Lerp(age,LipImpactAge,.54f*shoulder);
        }
        public static float Strength(float x,float crest) =>
            SmoothStep(0,1,InverseLerp(76,41,Abs(x))) *
            SmoothStep(0,1,InverseLerp(-65,-36,crest)) *
            SmoothStep(1,0,InverseLerp(-2,17,crest));
        public static float Scale(float x,float time) =>
            1+.058f*Sin(.25f*x+2*Frequency*time)+.016f*Sin(.48f*x-3*Frequency*time);
        // Match Section in SurfBreak.hlsl. At either end of a breaker the
        // height profile straightens first. Never pull an open tube through itself.
        public static Vector2 Offset(Color s,float q,float age,float w)
        {
            float Ramp(float a,float b,float v)=>SmoothStep(0,1,InverseLerp(a,b,v));
            float fold=Ramp(-11,-6,age)*Ramp(10,8.6f,age);
            float flatten=fold*(1-Ramp(.79f,.99f,w));
            float dx=s.r*Lerp(w,Ramp(.5f,.79f,w),fold);
            float shoulderZ=q+.96f*dx;
            float h=Lerp(s.g,2.7f*Exp(-shoulderZ*shoulderZ/30.25f),flatten);
            return new Vector2(dx,h*w);
        }
        public static Vector3 At(Texture2D section, float x, float q, float time)
        {
            float crest=Crest(x,time), age=Age(x,time);
            var s=section.GetPixelBilinear(Clamp01(q/44+.5f),Clamp01((age+16)/34));
            var o=Offset(s,q,age,Strength(x,crest));
            return new Vector3(x,Sea+o.y*Scale(x,time),crest+q+o.x);
        }
    }
}
