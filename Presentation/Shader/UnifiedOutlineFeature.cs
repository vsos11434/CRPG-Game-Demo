using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class UnifiedOutlineFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class Settings
    {
        [Header("遮罩设置（阶段1）")]
        public LayerMask outlineLayer;

        public Material maskMaterial;

        [Header("描边设置（阶段2）")]
        public Material outlineMaterial;

        public Color outlineColor = Color.white;
        [Range(1, 5)] public float outlineWidth = 1f;
    }

    public Settings settings = new Settings();
    private CustomRenderPass m_ScriptablePass;

    public override void Create()
    {
        if (settings.maskMaterial == null || settings.outlineMaterial == null) return;

        m_ScriptablePass = new CustomRenderPass(settings);
        m_ScriptablePass.renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (settings.maskMaterial == null || settings.outlineMaterial == null) return;

        if (HoverOutliner.ActiveHoverCount <= 0) return;

        renderer.EnqueuePass(m_ScriptablePass);
    }

    private class CustomRenderPass : ScriptableRenderPass
    {
        private Settings settings;
        private FilteringSettings filteringSettings;

        private List<ShaderTagId> shaderTagIds = new List<ShaderTagId>()
        {
            new ShaderTagId("UniversalForward"),
            new ShaderTagId("SRPDefaultUnlit")
        };

        public CustomRenderPass(Settings settings)
        {
            this.settings = settings;
            this.filteringSettings = new FilteringSettings(RenderQueueRange.all, settings.outlineLayer);
        }

        private class PassData
        {
            public TextureHandle maskTexture;
            public RendererListHandle rendererListHandle;
            public Material outlineMat;
            public TextureHandle activeColor;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            TextureHandle activeColor = resourceData.activeColorTexture;

            RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
            desc.colorFormat = RenderTextureFormat.ARGB32;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            TextureHandle maskTex = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_MyOutlineMask", false, FilterMode.Bilinear);

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Step 1: Draw Mask", out var passData))
            {
                SortingCriteria sorting = SortingCriteria.CommonTransparent;
                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(shaderTagIds, renderingData, cameraData, lightData, sorting);
                drawingSettings.overrideMaterial = settings.maskMaterial;

                passData.rendererListHandle = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings));
                builder.UseRendererList(passData.rendererListHandle);

                builder.SetRenderAttachment(maskTex, 0, AccessFlags.Write);

                builder.SetGlobalTextureAfterPass(maskTex, Shader.PropertyToID("_GlobalOutlineMask"));

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    context.cmd.ClearRenderTarget(false, true, Color.clear);
                    context.cmd.DrawRendererList(data.rendererListHandle);
                });
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Step 2: Draw Outline", out var passData))
            {
                passData.outlineMat = settings.outlineMaterial;
                passData.maskTexture = maskTex;

                builder.UseTexture(maskTex, AccessFlags.Read);
                builder.SetRenderAttachment(activeColor, 0, AccessFlags.Write);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    data.outlineMat.SetTexture("_GlobalOutlineMask", data.maskTexture);
                    data.outlineMat.SetFloat("_OutlineWidth", settings.outlineWidth);

#pragma warning disable CS0618
                    context.cmd.DrawMesh(RenderingUtils.fullscreenMesh, Matrix4x4.identity, data.outlineMat, 0, 0);
#pragma warning restore CS0618
                });
            }
        }

        [System.Obsolete]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        { }
    }
}