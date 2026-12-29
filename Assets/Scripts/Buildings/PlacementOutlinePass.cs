using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws everything using the PlacementPreview shader into a mask, then outlines that mask in screen space.
// Working from the combined silhouette keeps the line even on hard edges and on models made of several parts.
// The mask holds the colour of what was drawn, so every outline matches what it goes around.
public class PlacementOutlinePass : ScriptableRenderPass
{
    static readonly ShaderTagId MaskTag = new("PlacementOutlineMask");

    readonly Material material;
    readonly int initPass, stepPass, outlinePass;

    static readonly int MetersId = Shader.PropertyToID("_OutlineMeters");
    static readonly int MinPixelsId = Shader.PropertyToID("_OutlineMinPixels");
    static readonly int MaxPixelsId = Shader.PropertyToID("_OutlineMaxPixels");
    static readonly int PixelsId = Shader.PropertyToID("_OutlinePixels");
    static readonly int StepId = Shader.PropertyToID("_OutlineStep");
    static readonly int MaskId = Shader.PropertyToID("_OutlineMask");

    // Middle of the outlined model. Its distance to the camera decides how thick the outline is.
    public Vector3 Center { get; set; }

    class MaskData { public RendererListHandle renderers; }
    class BlitData { public TextureHandle source, mask; public Material material; public int pass; public float step, width; }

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

        float width = GetPixelWidth(cameraData.camera, cameraData.cameraTargetDescriptor.height);
        if (width <= 0f) return;

        // Same size and MSAA as the camera color, so the camera depth can be used for occlusion
        TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
        desc.name = "_PlacementOutlineMask";
        desc.format = GraphicsFormat.R8G8B8A8_UNorm;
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
            AddBlit(graph, "Placement Outline Flood", flood, next, stepPass, step: step);
            flood = next;
        }

        AddBlit(graph, "Placement Outline", flood, resources.activeColorTexture, outlinePass, width: width, colors: mask);
    }

    // The outline has a fixed width in the world, so it keeps its proportion to the model at every
    // distance and zoom. The limits keep it visible from far away and out of the way up close.
    float GetPixelWidth(Camera camera, float screenHeight)
    {
        float pixelsPerMeter = screenHeight * 0.5f * camera.projectionMatrix.m11;
        if (!camera.orthographic)
            pixelsPerMeter /= Mathf.Max(0.1f, Vector3.Distance(camera.transform.position, Center));

        float resolution = screenHeight / 1080f;   // same look at every resolution
        float min = material.GetFloat(MinPixelsId) * resolution;
        float max = Mathf.Max(min, material.GetFloat(MaxPixelsId) * resolution);
        float meters = material.GetFloat(MetersId);
        return meters <= 0f ? 0f : Mathf.Clamp(meters * pixelsPerMeter, min, max);
    }

    void AddBlit(RenderGraph graph, string name, TextureHandle source, TextureHandle target, int pass, float step = 0f, float width = 0f,
        TextureHandle colors = default)
    {
        using var builder = graph.AddRasterRenderPass<BlitData>(name, out var data);
        data.source = source;
        data.mask = colors;
        data.material = material;
        data.pass = pass;
        data.step = step;
        data.width = width;

        builder.UseTexture(source);
        if (colors.IsValid()) builder.UseTexture(colors);
        builder.SetRenderAttachment(target, 0);
        builder.AllowGlobalStateModification(true);   // for the step size and width
        builder.SetRenderFunc(static (BlitData d, RasterGraphContext ctx) =>
        {
            ctx.cmd.SetGlobalFloat(StepId, d.step);
            ctx.cmd.SetGlobalFloat(PixelsId, d.width);
            if (d.mask.IsValid()) ctx.cmd.SetGlobalTexture(MaskId, d.mask);
            Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1f, 1f, 0f, 0f), d.material, d.pass);
        });
    }
}
