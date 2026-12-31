using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws the depth of everything before its colours, so nothing gets its light worked out and is covered afterwards. In a
// room full of lamps that saves more than it costs. Not outside: a big factory has too many parts to draw twice.
// URP can do this itself (Depth Priming), but not together with MSAA.
public class DepthFirstPass : ScriptableRenderPass
{
    private static readonly ShaderTagId DepthOnly = new("DepthOnly");

    private class PassData
    {
        public RendererListHandle Parts;
    }

    public DepthFirstPass() => renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
        DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(DepthOnly, rendering, frameData.Get<UniversalCameraData>(),
            frameData.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
        FilteringSettings opaque = new(RenderQueueRange.opaque);

        using var builder = graph.AddRasterRenderPass<PassData>("Depth first", out PassData data);
        data.Parts = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, opaque));
        builder.UseRendererList(data.Parts);
        builder.SetRenderAttachmentDepth(frameData.Get<UniversalResourceData>().activeDepthTexture, AccessFlags.Write);
        builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) => context.cmd.DrawRendererList(pass.Parts));
    }
}
