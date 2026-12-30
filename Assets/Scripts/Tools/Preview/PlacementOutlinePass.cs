using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws everything using the PlacementPreview shader into a mask, then outlines that mask in screen space.
// Working from the combined silhouette keeps the line even on hard edges and on models made of several parts.
// The mask holds the colour of what was drawn, so every outline matches what it goes around.
// How wide the outline is, is on the material of the preview.
public class PlacementOutlinePass : ScriptableRenderPass
{
    private static readonly ShaderTagId MaskTag = new("PlacementOutlineMask");
    private static readonly int MetersId = Shader.PropertyToID("_OutlineMeters");
    private static readonly int MinPixelsId = Shader.PropertyToID("_OutlineMinPixels");
    private static readonly int MaxPixelsId = Shader.PropertyToID("_OutlineMaxPixels");
    private static readonly int PixelsId = Shader.PropertyToID("_OutlinePixels");
    private static readonly int StepId = Shader.PropertyToID("_OutlineStep");
    private static readonly int MaskId = Shader.PropertyToID("_OutlineMask");

    private class MaskData
    {
        public RendererListHandle Renderers;
    }

    private class BlitData
    {
        public TextureHandle Source;
        public TextureHandle Mask;
        public Material Material;
        public int Pass;
        public float Step;
        public float Width;
    }

    // Middle of the outlined model. Its distance to the camera decides how thick the outline is.
    public Vector3 Center { get; set; }

    private readonly Material material;
    private readonly int initPass;
    private readonly int stepPass;
    private readonly int outlinePass;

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

        UniversalResourceData resources = frameData.Get<UniversalResourceData>();
        UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
        float width = GetPixelWidth(cameraData.camera, cameraData.cameraTargetDescriptor.height);
        if (width <= 0f) return;

        // Same size and MSAA as the camera color, so the camera depth can be used for occlusion
        TextureDesc maskDesc = graph.GetTextureDesc(resources.activeColorTexture);
        maskDesc.name = "_PlacementOutlineMask";
        maskDesc.format = GraphicsFormat.R8G8B8A8_UNorm;
        maskDesc.clearBuffer = true;
        maskDesc.clearColor = Color.clear;

        TextureHandle mask = graph.CreateTexture(maskDesc);
        DrawMask(graph, frameData, mask, resources.activeDepthTexture);
        TextureHandle flood = Flood(graph, mask, maskDesc, width);
        AddBlit(graph, "Placement Outline", flood, resources.activeColorTexture, outlinePass, width: width, mask: mask);
    }

    // The outline has a fixed width in the world, so it keeps its proportion to the model at every
    // distance and zoom. The limits keep it visible from far away and out of the way up close.
    private float GetPixelWidth(Camera camera, float screenHeight)
    {
        float meters = material.GetFloat(MetersId);
        if (meters <= 0f) return 0f;

        float pixelsPerMeter = screenHeight * 0.5f * camera.projectionMatrix.m11;
        if (!camera.orthographic)
            pixelsPerMeter /= Mathf.Max(0.1f, Vector3.Distance(camera.transform.position, Center));

        float resolution = screenHeight / 1080f;   // same look at every resolution
        float least = material.GetFloat(MinPixelsId) * resolution;
        float most = Mathf.Max(least, material.GetFloat(MaxPixelsId) * resolution);
        return Mathf.Clamp(meters * pixelsPerMeter, least, most);
    }

    private static void DrawMask(RenderGraph graph, ContextContainer frameData, TextureHandle mask, TextureHandle depth)
    {
        UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
        DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(MaskTag, renderingData,
            frameData.Get<UniversalCameraData>(), frameData.Get<UniversalLightData>(), SortingCriteria.CommonTransparent);

        using var builder = graph.AddRasterRenderPass<MaskData>("Placement Outline Mask", out MaskData data);
        data.Renderers = graph.CreateRendererList(new RendererListParams(
            renderingData.cullResults, drawing, new FilteringSettings(RenderQueueRange.all)));

        builder.UseRendererList(data.Renderers);
        builder.SetRenderAttachment(mask, 0);
        builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
        builder.SetRenderFunc(static (MaskData mask, RasterGraphContext context) =>
            context.cmd.DrawRendererList(mask.Renderers));
    }

    // Jump flood: halving steps let every pixel within the width find its nearest mask pixel
    private TextureHandle Flood(RenderGraph graph, TextureHandle mask, TextureDesc desc, float width)
    {
        desc.name = "_PlacementOutlineFlood";
        desc.format = GraphicsFormat.R16G16_SFloat;
        desc.msaaSamples = MSAASamples.None;
        desc.filterMode = FilterMode.Point;
        desc.clearBuffer = false;

        TextureHandle flood = graph.CreateTexture(desc);
        AddBlit(graph, "Placement Outline Init", mask, flood, initPass);

        int firstStep = Mathf.NextPowerOfTwo(Mathf.CeilToInt(width) + 2) / 2;
        for (int step = firstStep; step >= 1; step /= 2)
        {
            TextureHandle next = graph.CreateTexture(desc);
            AddBlit(graph, "Placement Outline Flood", flood, next, stepPass, step: step);
            flood = next;
        }
        return flood;
    }

    private void AddBlit(RenderGraph graph, string name, TextureHandle source, TextureHandle target, int pass,
        float step = 0f, float width = 0f, TextureHandle mask = default)
    {
        using var builder = graph.AddRasterRenderPass<BlitData>(name, out BlitData data);
        data.Source = source;
        data.Mask = mask;
        data.Material = material;
        data.Pass = pass;
        data.Step = step;
        data.Width = width;

        builder.UseTexture(source);
        if (mask.IsValid()) builder.UseTexture(mask);
        builder.SetRenderAttachment(target, 0);
        builder.AllowGlobalStateModification(true);   // for the step size and width
        builder.SetRenderFunc(static (BlitData blit, RasterGraphContext context) =>
        {
            context.cmd.SetGlobalFloat(StepId, blit.Step);
            context.cmd.SetGlobalFloat(PixelsId, blit.Width);
            if (blit.Mask.IsValid()) context.cmd.SetGlobalTexture(MaskId, blit.Mask);
            Blitter.BlitTexture(context.cmd, blit.Source, new Vector4(1f, 1f, 0f, 0f), blit.Material, blit.Pass);
        });
    }
}
