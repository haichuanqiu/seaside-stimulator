using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // One reusable emitter per mover. Positions are world-space soles on land,
    // or the centre of buoyancy in water. No dependency on a character rig.
    public sealed class ShoreContact
    {
        const int LandLimit=8, Samples=6;
        static readonly List<ShoreContact> sources=new();
        static readonly ShoreContact[] near=new ShoreContact[LandLimit];
        static readonly Vector4[] paths=new Vector4[LandLimit*Samples], regions=new Vector4[LandLimit];
        static readonly int Trails=Shader.PropertyToID("_ShorePaths");
        static readonly int Regions=Shader.PropertyToID("_ShoreRegions");
        static readonly int Count=Shader.PropertyToID("_ShoreCount");
        internal static ShoreContact Current {get; private set;}
        internal Transform Actor {get; private set;}
        internal Vector3 Position, Axis, Tail, Wake;
        internal bool Swimming;
        readonly Vector4[] grassTrail=new Vector4[Samples];
        int frame;
        float distance;
        bool grassInitialized;

        internal static bool NearDoor(Transform door,float width,float reach,out float side)
        {
            side=0;
            foreach(var source in sources)
            {
                if(!source.Actor || source.Swimming || !source.Actor.gameObject.activeInHierarchy ||
                    source.Actor.gameObject.scene!=door.gameObject.scene)continue;
                var local=door.InverseTransformPoint(source.Position+Vector3.up*.9f);
                if(Mathf.Abs(local.x)>=width || Mathf.Abs(local.y)>=2f || Mathf.Abs(local.z)>=reach)continue;
                side=local.z;
                return true;
            }
            return false;
        }

        public void Release()
        {
            if(!grassInitialized)return;
            grassInitialized=false;
            Actor=null;
            if(Current==this)Current=null;
            sources.Remove(this);
            if(sources.Count!=0)return;
            RenderPipelineManager.beginContextRendering-=Publish;
            Shader.SetGlobalInt(Count,0);
        }

        public void Present(Transform actor, Vector3 foot, bool grounded, bool swimming,
            Vector3 axis, bool local=false)
        {
            if(!grassInitialized)
            {
                if(sources.Count==0)RenderPipelineManager.beginContextRendering+=Publish;
                sources.Add(this);
            }
            if(local)Current=this;
            Actor=actor;
            Position=foot;
            Axis=axis.sqrMagnitude>.001f ? axis.normalized : Vector3.forward;
            Swimming=swimming;
            float contact=grounded && !swimming ? 1f : 0f;
            if(frame!=Time.frameCount-1)grassInitialized=false;
            frame=Time.frameCount;
            var sample=new Vector4(foot.x,foot.y,foot.z,contact);
            if(!grassInitialized || (foot-(Vector3)grassTrail[0]).sqrMagnitude>9f)
            {
                for(int i=0;i<grassTrail.Length;i++)grassTrail[i]=new Vector4(foot.x,foot.y,foot.z,0);
                Tail=Wake=foot;
                grassInitialized=true;
            }
            // A chain of delayed positions keeps the wake continuous even at low frame rates.
            float dt=Time.deltaTime;
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt*90f),1,12);
            float follow=1f-Mathf.Exp(-dt*12f/steps);
            float attack=1f-Mathf.Exp(-dt*34f/steps);
            for(int k=0;k<steps;k++)
            {
                grassTrail[0]=Vector4.Lerp(grassTrail[0],sample,attack);
                for(int i=1;i<grassTrail.Length;i++)
                    grassTrail[i]=Vector4.Lerp(grassTrail[i],grassTrail[i-1],follow);
            }
            Wake=Vector3.Lerp(Wake,Tail,1-Mathf.Exp(-dt*3.1f));
            Tail=Vector3.Lerp(Tail,foot,1-Mathf.Exp(-dt*3.4f));
        }

        // Bounded insertion keeps the local character and the closest other
        // emitters. Land and water have separate budgets. No per-frame GC.
        internal static int Select(ShoreContact[] result, int scene, float sea, bool water)
        {
            var camera=Camera.main;
            var eye=camera ? camera.transform.position : Vector3.zero;
            int n=0;
            foreach(var item in sources)
            {
                if(item.frame!=Time.frameCount || !item.Actor || !item.Actor.gameObject.activeInHierarchy ||
                    (scene!=0 && item.Actor.gameObject.scene.handle!=scene))continue;
                if(water ? item.Position.y>sea+.5f : item.grassTrail[0].w+item.grassTrail[5].w<.002f)continue;
                item.distance=item==Current ? -1 : (item.Position-eye).sqrMagnitude;
                int slot=n;
                while(slot>0 && result[slot-1].distance>item.distance)
                {
                    if(slot<result.Length)result[slot]=result[slot-1];
                    slot--;
                }
                if(slot==result.Length)continue;
                result[slot]=item;
                if(n<result.Length)n++;
            }
            System.Array.Clear(result,n,result.Length-n);
            return n;
        }

        static void Publish(ScriptableRenderContext context,List<Camera> cameras)
        {
            int count=Select(near,Current?.Actor ? Current.Actor.gameObject.scene.handle : 0,0,false);
            for(int i=0;i<count;i++)
            {
                var trail=near[i].grassTrail;
                var center=(Vector3)trail[0];
                float reach=0;
                for(int j=0;j<Samples;j++)
                {
                    paths[i*Samples+j]=trail[j];
                    reach=Mathf.Max(reach,(center-(Vector3)trail[j]).sqrMagnitude);
                }
                float radius=Mathf.Sqrt(reach)+1;
                regions[i]=new Vector4(center.x,center.z,radius*radius,0);
            }
            if(count>0)
            {
                Shader.SetGlobalVectorArray(Trails,paths);
                Shader.SetGlobalVectorArray(Regions,regions);
            }
            Shader.SetGlobalInt(Count,count);
        }
    }
}
