using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws everything using the PlacementPreview shader into a mask, then outlines that mask in screen space.
// Working from the combined silhouette keeps the line even on hard edges and on models made of several parts.
public class PlacementOutlinePass : ScriptableRenderPass
{
    static readonly ShaderTagId MaskTag = new("PlacementOutlineMask");

    readonly Material material;
    readonly int initPass, stepPass, outlinePass;

    static readonly int WidthId = Shader.PropertyToID("_OutlineWidth");
    static readonly int StepId = Shader.PropertyToID("_OutlineStep");

    class MaskData { public RendererListHandle renderers; }
    class BlitData { public TextureHandle source; public Material material; public int pass; public float step; }

    public PlacementOutlinePass(Material material)
    {
        this.material = material;
        initPass = material.FindPass("PreviewFloodInit");
        stepPass = material.FindPass("PreviewFloodStep");
        outlinePass = material.FindPass("PreviewOutline");
        renderPassEvent = RenderPassEvent.AfterRenderingTransparents;   // before post, so bloom affects it
        requiresIntermediateTexture = true;
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        if (!material || initPass < 0 || stepPass < 0 || outlinePass < 0) return;

        var resources = frameData.Get<UniversalResourceData>();
        var renderingData = frameData.Get<UniversalRenderingData>();
        var cameraData = frameData.Get<UniversalCameraData>();
        var lightData = frameData.Get<UniversalLightData>();

        // The shader does the same scaling, so the outline is equally thick at every resolution
        float width = material.GetFloat(WidthId) * cameraData.cameraTargetDescriptor.height / 1080f;
        if (width <= 0f) return;

        // Same size and MSAA as the camera color, so the camera depth can be used for occlusion
        TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
        desc.name = "_PlacementOutlineMask";
        desc.format = GraphicsFormat.R8_UNorm;
        desc.clearBuffer = true;
        desc.clearColor = Color.clear;
        TextureHandle mask = graph.CreateTexture(desc);

        using (var builder = graph.AddRasterRenderPass<MaskData>("Placement Outline Mask", out var data))
        {
            DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(
                MaskTag, renderingData, cameraData, lightData, SortingCriteria.CommonTransparent);
            data.renderers = graph.CreateRendererList(new RendererListParams(
                renderingData.cullResults, drawing, new FilteringSettings(RenderQueueRange.all)));

            builder.UseRendererList(data.renderers);
            builder.SetRenderAttachment(mask, 0);
            builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
            builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) =>
                ctx.cmd.DrawRendererList(d.renderers));
        }

        // Jump flood: halving steps let every pixel within the width find its nearest mask pixel
        TextureDesc floodDesc = desc;
        floodDesc.name = "_PlacementOutlineFlood";
        floodDesc.format = GraphicsFormat.R16G16_SFloat;
        floodDesc.msaaSamples = MSAASamples.None;
        floodDesc.filterMode = FilterMode.Point;
        floodDesc.clearBuffer = false;

        TextureHandle flood = graph.CreateTexture(floodDesc);
        AddBlit(graph, "Placement Outline Init", mask, flood, initPass);

        for (int step = Mathf.NextPowerOfTwo(Mathf.CeilToInt(width) + 2) / 2; step >= 1; step /= 2)
        {
            TextureHandle next = graph.CreateTexture(floodDesc);
            AddBlit(graph, "Placement Outline Flood", flood, next, stepPass, step);
            flood = next;
        }

        AddBlit(graph, "Placement Outline", flood, resources.activeColorTexture, outlinePass);
    }

    void AddBlit(RenderGraph graph, string name, TextureHandle source, TextureHandle target, int pass, float step = 0f)
    {
        using var builder = graph.AddRasterRenderPass<BlitData>(name, out var data);
        data.source = source;
        data.material = material;
        data.pass = pass;
        data.step = step;

        builder.UseTexture(source);
        builder.SetRenderAttachment(target, 0);
        builder.AllowGlobalStateModification(true);   // for the step size
        builder.SetRenderFunc(static (BlitData d, RasterGraphContext ctx) =>
        {
            ctx.cmd.SetGlobalFloat(StepId, d.step);
            Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, d.pass);
        });
    }
}
