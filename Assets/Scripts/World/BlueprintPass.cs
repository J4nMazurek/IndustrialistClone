using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws a BlueprintMesh straight over the picture. The first one also darkens the scene before that.
public class BlueprintPass : ScriptableRenderPass
{
    public BlueprintMesh Shapes { get; }
    public bool Darkens { get; set; }

    private readonly Material material;
    private readonly int darkenPass, gridPass, shapesPass;

    private class PassData
    {
        public Material Material;
        public Mesh Mesh;
        public int DarkenPass, GridPass, ShapesPass;   // -1 = skip it
    }

    public BlueprintPass(Material material, BlueprintMesh shapes, RenderPassEvent when)
    {
        this.material = material;
        Shapes = shapes;
        renderPassEvent = when;
        darkenPass = material.FindPass("BlueprintDarken");
        gridPass = material.FindPass("BlueprintGrid");
        shapesPass = material.FindPass("BlueprintShapes");
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        if (!material) return;
        UniversalResourceData resources = frameData.Get<UniversalResourceData>();

        using var builder = graph.AddRasterRenderPass<PassData>("Blueprint", out PassData data);
        data.Material = material;
        data.Mesh = Shapes.Mesh;
        data.DarkenPass = Darkens ? darkenPass : -1;
        data.GridPass = Darkens ? gridPass : -1;
        data.ShapesPass = Shapes.IsEmpty ? -1 : shapesPass;

        builder.SetRenderAttachment(resources.activeColorTexture, 0);
        builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
        builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
        {
            if (d.DarkenPass >= 0)
                context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.DarkenPass, MeshTopology.Triangles, 3);
            if (d.GridPass >= 0)
                context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, d.GridPass, MeshTopology.Triangles, 6);
            if (d.ShapesPass >= 0)
                context.cmd.DrawMesh(d.Mesh, Matrix4x4.identity, d.Material, 0, d.ShapesPass);
        });
    }
}
