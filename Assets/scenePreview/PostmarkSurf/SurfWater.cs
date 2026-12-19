using GoodWater;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // World-space queries for paddling and the camera. The surf solver itself
    // stays on the lower branch of the folded sheet in SurfLine.At.
    sealed class SurfWater
    {
        readonly Texture2D sections;
        readonly GoodWaterSurface ocean;
        readonly Collider sand;
        readonly Vector4 footprint;

        public SurfWater(Texture2D profiles, GoodWaterSurface surface, MaterialPropertyBlock props)
        {
            sections=profiles;
            ocean=surface;
            if(ocean && ocean.shorelineTerrain)
                sand=ocean.shorelineTerrain.GetComponentInChildren<MeshCollider>();
            footprint=props.GetVector("_IslandFootprint");
            if(footprint.w<=0)footprint=new Vector4(.1f,28.34f,1.36f,27.2f);
        }

        public float Ground(Vector3 p)
        {
            var ray=new Ray(new Vector3(p.x,12,p.z),Vector3.down);
            if(sand && sand.Raycast(ray,out var hit,32))return hit.point.y;
            return -20;
        }

        public static float NearbyTime(Vector3 p,float clock) =>
            clock+Round((p.z-SurfLine.Crest(p.x,clock))/SurfLine.Span)*SurfLine.Period;

        static float Ramp(float a,float b,float v)=>SmoothStep(0,1,InverseLerp(a,b,v));

        // lo to hi follows increasing world Z, even on the returning sheet
        // where the material coordinate runs from 6 back towards 2.
        float Invert(float dz,float age,float strength,float lo,float hi,out float elevation)
        {
            var uv=Clamp01((age+16)/34);
            float q=0;
            elevation=0;
            for(int i=0;i<10;i++)
            {
                q=(lo+hi)*.5f;
                Vector2 offset=SurfLine.Offset(sections.GetPixelBilinear(q/44+.5f,uv),q,age,strength);
                elevation=offset.y;
                if(q+offset.x<dz)lo=q;else hi=q;
            }
            return q;
        }

        // A swimmer entering from the open face is supported by the bottom
        // branch. The returning sheet above them is a ceiling, not a floor.
        public bool Pocket(Vector3 p,float clock,bool onFace,float head,out bool contact)
        {
            contact=false;
            float t=NearbyTime(p,clock);
            float crest=SurfLine.Crest(p.x,t);
            float dz=p.z-crest;
            if(dz<-.5f || dz>9)return false;
            float age=SurfLine.Age(p.x,t),strength=SurfLine.Strength(p.x,crest);
            if(age < -10 || age>9.85f || strength<.45f)return false;
            Vector3 lip=SurfLine.At(sections,p.x,2,t);
            Vector3 wall=SurfLine.At(sections,p.x,6,t);
            // The face is already steep just before the two branches cross.
            // A fast approach can reach that wall before a roof has formed.
            if(lip.z<wall.z-1.05f || p.z>lip.z+3)return false;
            // Going over the back of the crest must not drop a paddler
            // through the roof just because their XZ now overlaps the tube.
            if(!onFace && (p.z<wall.z-.12f || p.y>wall.y+.08f))return false;
            if(p.z<=wall.z+.16f)
            {
                contact=true;
                return true;
            }
            if(p.z>lip.z)return true;
            Invert(dz,age,strength,6,2,out float ceiling);
            float underside=SurfLine.Sea+ceiling*SurfLine.Scale(p.x,t);
            // The advancing wall can also reach the body while the lip is
            // still high overhead. Leave clearance for the swimmer's chest.
            contact=p.z-wall.z<.53f || underside<=p.y+head;
            return true;
        }

        public bool Takeoff(Vector3 p,float clock,out float face)
        {
            float t=NearbyTime(p,clock);
            float crest=SurfLine.Crest(p.x,t);
            float age=SurfLine.Age(p.x,t);
            float strength=SurfLine.Strength(p.x,crest);
            face=0;
            if(age < -15.9f || age>4.55f || strength<.8f || p.x>29)return false;
            float dz=p.z-crest;
            if(dz<1 || dz>11)return false;
            face=Invert(dz,age,strength,6,12,out _);
            if(face<7.16f || face>11.35f)return false;
            // A board already climbing the roof cannot pop through it to
            // catch the lower face at the same horizontal coordinate.
            return Abs(SurfLine.At(sections,p.x,face,t).y-p.y)<.38f;
        }

        public float Height(Vector3 p,float clock,bool camera=false,float lowerFace=0)
        {
            float t=NearbyTime(p,clock);
            float crest=SurfLine.Crest(p.x,t);
            float dz=p.z-crest;
            float age=SurfLine.Age(p.x,t);
            float strength=SurfLine.Strength(p.x,crest);
            float baseY=ocean?ocean.SampleHeight(p):SurfLine.Sea;
            float y=baseY;
            if(strength>.001f && Abs(dz)<22)
            {
                float fold=Ramp(-11,-6,age)*Ramp(10,8.6f,age);
                float hold=Max(strength,Ramp(.38f,.61f,strength)*fold);
                float h;
                // Keep the same two monotone branches as the roof flattens.
                // Switching the entire lookup at a particular age makes the
                // board jump between two water heights in one frame.
                var tip=sections.GetPixelBilinear(2f/44+.5f,Clamp01((age+16)/34));
                var lip=SurfLine.Offset(tip,2,age,strength);
                float gap=dz-2-lip.x;
                if(gap<=0)Invert(dz,age,strength,-22,2,out h);
                else
                {
                    Invert(dz,age,strength,2,22,out h);
                    // Only the camera needs an approach margin ahead of the
                    // roof. Never add this volume to the swimmer's buoyancy.
                    if(camera)
                    {
                        float bridge=Ramp(-12,-10,age)*(1-Ramp(9.85f,11.8f,age));
                        h=Lerp(h,lip.y,bridge*(1-Ramp(0,2.65f,gap)));
                    }
                }
                if(lowerFace>0 && gap<2.65f)
                {
                    Invert(dz,age,strength,6,22,out float face);
                    h=Lerp(h,face,lowerFace);
                }
                y=Lerp(baseY,SurfLine.Sea,hold)+h*SurfLine.Scale(p.x,t);
            }
            if(age>5.78f && ocean && ocean.shorelineTerrain && Abs(p.x)<65)
                y=Wash(p,t,age,crest,y,camera);
            return y;
        }

        // Low-frequency counterpart of SurfBreak.Runout. Ignore small foam
        // folds so that a camera or a board never vibrates with individual balls.
        float Wash(Vector3 p,float t,float age,float crest,float y,bool camera)
        {
            var terrain=ocean.shorelineTerrain;
            var local=terrain.InverseTransformPoint(p);
            if(local.z>=footprint.y+1)return y;
            float u=Abs(local.x-footprint.x)/footprint.w;
            float rz=footprint.w/footprint.z*terrain.lossyScale.z;
            float beach=terrain.position.z+footprint.y*terrain.lossyScale.z-rz;
            float side=Clamp01((u-.8f)/.26f);
            float arc=Min(.8f,u)+.13f*side*(2-side);
            float bend=rz*(1-Sqrt(1-arc*arc));
            float travel=SurfLine.Start+t*SurfLine.Speed+6.37f;
            float front=crest+4.82f+.4f*Ramp(4.65f,6.5f,age)+1.15f*Ramp(6.1f,9.9f,age);
            float bay=1-Ramp(1.01f,1.84f,u);
            front+=bay*Ramp(7.1f,10.2f,age)*Ramp(-15,-1,travel-beach)*(bend-2.6f+.7f*(travel-front));
            float behind=front-p.z;
            if(behind < -2 || behind>19)return y;
            float bed=Ground(p)-SurfLine.Sea;
            float arrival=front-beach-bend;
            float rush=Ramp(-1.95f,3.1f,arrival)*(1-Ramp(3.1f,12.6f,arrival));
            float wash=bay*Ramp(-2,-.68f,bed)*(1-Ramp(.63f,1.15f,bed))
                *Ramp(-1.6f,.2f,behind)*(1-Ramp(13,19,behind));
            y=Lerp(y,SurfLine.Sea-.08f+(.46f+.36f*ocean.shoreRunup)*rush,wash);
            float foam=Ramp(5.78f,7.46f,age)*Ramp(-1.1f,.18f,behind)*(1-Ramp(.32f,2.8f,behind));
            return y+foam*(camera?1.04f:.42f)*(1-.82f*Ramp(-1.55f,.05f,bed));
        }
    }
}
