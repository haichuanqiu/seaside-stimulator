using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering;

namespace CoralBayNext.Presentation
{
    public sealed class IslandExposureFeature : ScriptableRendererFeature
    {
        public Shader shader;
        [Range(0,2)] public float maxLiftEV=1.25f;
        [Range(0,.6f)] public float maxCutEV=.18f;
        Meter pass;

        public override void Create()
        {
            pass?.Release();
            pass=shader?new Meter(shader):null;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data)
        {
            var camera=data.cameraData.camera;
            if(pass==null || !Application.isPlaying || camera.cameraType!=CameraType.Game ||
               data.cameraData.renderType!=CameraRenderType.Base || !camera.CompareTag("MainCamera"))return;
            var sun=RenderSettings.sun;
            if(!sun || !sun.isActiveAndEnabled)return;
            float daylight=Mathf.InverseLerp(.02f,.48f,sun.intensity);
            pass.Set(camera,daylight,maxLiftEV,maxCutEV);
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing){pass?.Release();pass=null;}

        sealed class Meter : ScriptableRenderPass
        {
            readonly Material material;
            readonly RTHandle[] history=new RTHandle[2];
            int index,frame=-10;
            Camera previous;
            static readonly int History=Shader.PropertyToID("_BayPreviousEV");
            static readonly int Exposure=Shader.PropertyToID("_BayCurrentEV");
            static readonly int Parameters=Shader.PropertyToID("_BayMeter");
            public Meter(Shader shader)
            {
                material=CoreUtils.CreateEngineMaterial(shader);
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture=true;
            }
            public void Release()
            {
                CoreUtils.Destroy(material);
                foreach(var r in history)r?.Release();
            }
            public void Set(Camera camera,float day,float lift,float cut)
            {
                bool reset=previous!=camera || Time.frameCount-frame>1;
                previous=camera;
                frame=Time.frameCount;
                material.SetVector(Parameters,new Vector4(lift*day,cut*day,Mathf.Min(.1f,Time.unscaledDeltaTime),reset?1:0));
            }

            sealed class Data { public TextureHandle source; public Material material; public int pass; }

            public override void RecordRenderGraph(RenderGraph graph,ContextContainer context)
            {
                var resources=context.Get<UniversalResourceData>();
                if(resources.isActiveTargetBackBuffer)return;
                for(int i=0;i<2;i++)
                    history[i]??=RTHandles.Alloc(1,1,colorFormat:GraphicsFormat.R16_SFloat,name:"Island EV "+i);
                var src=resources.activeColorTexture;
                var old=graph.ImportTexture(history[index]);
                material.SetTexture(History,history[index].rt);
                index=1-index;
                var next=graph.ImportTexture(history[index]);
                material.SetTexture(Exposure,history[index].rt);
                var desc=graph.GetTextureDesc(src);
                desc.name="Island adapted color";
                desc.clearBuffer=false;
                var output=graph.CreateTexture(desc);
                void Draw(string name,int pass,TextureHandle input,TextureHandle target)
                {
                    using var builder=graph.AddRasterRenderPass<Data>(name,out var data);
                    data.source=src;
                    data.material=material;
                    data.pass=pass;
                    builder.UseTexture(src);
                    builder.UseTexture(input);
                    builder.SetRenderAttachment(target,0,AccessFlags.Write);
                    builder.SetRenderFunc(static (Data d,RasterGraphContext ctx)=>
                        Blitter.BlitTexture(ctx.cmd,d.source,new Vector4(1,1,0,0),d.material,d.pass));
                }
                Draw("Island center metering",0,old,next);
                Draw("Island eye adaptation",1,next,output);
                resources.cameraColor=output;
            }
        }
    }
}
