using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PearlResort
{
    internal sealed class LagoonDivePass : ScriptableRenderPass
    {
        readonly Renderer surface;
        readonly MaterialPropertyBlock properties;

        internal LagoonDivePass(Renderer surface, MaterialPropertyBlock properties)
        {
            this.surface = surface;
            this.properties = properties;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth);
        }

        sealed class DrawData
        {
            public Material material;
            public int shaderPass;
            public MaterialPropertyBlock properties;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            // The surface owns the material. Resolve it per graph, keeping the pass index paired with it.
            if (!surface) return;
            var material = surface.sharedMaterial;
            if (!material || !material.shader) return;
            int shaderPass = material.FindPass("WaterColumn");
            var resources = frameData.Get<UniversalResourceData>();
            if (shaderPass < 0 || !resources.cameraDepthTexture.IsValid() || !resources.cameraOpaqueTexture.IsValid()) return;
            using var builder = graph.AddRasterRenderPass<DrawData>("Lagoon underwater visibility", out var data);
            data.material = material;
            data.shaderPass = shaderPass;
            data.properties = properties;
            builder.UseTexture(resources.cameraDepthTexture);
            builder.UseTexture(resources.cameraOpaqueTexture);
            var shadows = resources.mainShadowsTexture;
            if (shadows.IsValid()) builder.UseTexture(shadows);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (DrawData draw, RasterGraphContext context) =>
            {
                if (!draw.material) return;
                context.cmd.DrawProcedural(Matrix4x4.identity, draw.material, draw.shaderPass,
                    MeshTopology.Triangles, 3, 1, draw.properties);
            });
        }
    }
}

