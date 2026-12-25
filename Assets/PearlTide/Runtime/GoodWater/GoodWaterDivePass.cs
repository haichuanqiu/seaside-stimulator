using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PearlWater
{
    internal sealed class GoodWaterDivePass : ScriptableRenderPass
    {
        readonly Material material;
        readonly MaterialPropertyBlock properties;
        readonly int shaderPass;

        internal GoodWaterDivePass(Material material, MaterialPropertyBlock properties)
        {
            this.material = material;
            this.properties = properties;
            shaderPass = material.FindPass("WaterColumn");
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth);
        }

        sealed class DrawData
        {
            public GoodWaterDivePass pass;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (shaderPass < 0 || !resources.cameraDepthTexture.IsValid() || !resources.cameraOpaqueTexture.IsValid()) return;
            using var builder = graph.AddRasterRenderPass<DrawData>("Lagoon underwater visibility", out var data);
            data.pass = this;
            builder.UseTexture(resources.cameraDepthTexture);
            builder.UseTexture(resources.cameraOpaqueTexture);
            var shadows = resources.mainShadowsTexture;
            if (shadows.IsValid()) builder.UseTexture(shadows);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (DrawData draw, RasterGraphContext context) =>
            {
                var p = draw.pass;
                context.cmd.DrawProcedural(Matrix4x4.identity, p.material, p.shaderPass,
                    MeshTopology.Triangles, 3, 1, p.properties);
            });
        }
    }
}
