using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws an XRayMesh straight over the picture. If it has a background, it first darkens the scene and draws the grid.
public class XRayPass : ScriptableRenderPass
{
    private const int ScreenCorners = 3;   // one triangle that is bigger than the screen
    private const int GridCorners = 6;     // two triangles

    private readonly Material material;
    private readonly XRayMesh shapes;
    private readonly bool hasBackground;
    private readonly int darkenPass;
    private readonly int gridPass;
    private readonly int shapesPass;

    // What the drawing needs, because it happens later than RecordRenderGraph
    private class PassData
    {
        public Material Material;
        public Mesh Mesh;
        public bool HasBackground;
        public bool HasShapes;
        public int DarkenPass;
        public int GridPass;
        public int ShapesPass;
    }

    public XRayPass(Material material, XRayMesh shapes, RenderPassEvent when, bool hasBackground)
    {
        this.material = material;
        this.shapes = shapes;
        this.hasBackground = hasBackground;
        renderPassEvent = when;
        darkenPass = material.FindPass("XRayDarken");
        gridPass = material.FindPass("XRayGrid");
        shapesPass = material.FindPass("XRayShapes");
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        if (!material) return;
        UniversalResourceData resources = frameData.Get<UniversalResourceData>();

        using var builder = graph.AddRasterRenderPass<PassData>("X-ray", out PassData data);
        data.Material = material;
        data.Mesh = shapes.Mesh;
        data.HasBackground = hasBackground;
        data.HasShapes = !shapes.IsEmpty;
        data.DarkenPass = darkenPass;
        data.GridPass = gridPass;
        data.ShapesPass = shapesPass;

        builder.SetRenderAttachment(resources.activeColorTexture, 0);
        builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
        builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) => Draw(pass, context.cmd));
    }

    private static void Draw(PassData pass, RasterCommandBuffer commands)
    {
        if (pass.HasBackground)
        {
            commands.DrawProcedural(Matrix4x4.identity, pass.Material, pass.DarkenPass, MeshTopology.Triangles, ScreenCorners);
            commands.DrawProcedural(Matrix4x4.identity, pass.Material, pass.GridPass, MeshTopology.Triangles, GridCorners);
        }
        if (pass.HasShapes)
            commands.DrawMesh(pass.Mesh, Matrix4x4.identity, pass.Material, 0, pass.ShapesPass);
    }
}
