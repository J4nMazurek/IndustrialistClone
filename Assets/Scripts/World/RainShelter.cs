using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A map of how high the machines around the camera are, seen from straight above. The rain shaders look in it
// for a roof over a drop or a spot on the ground. It is only drawn again when something is built or the
// camera gets close to its edge.
public class RainShelter
{
    private const int Pixels = 1024;
    private const float Size = 160f;     // metres
    private const float Step = 32f;      // metres the map moves at a time
    private const float LowestRoof = 1f; // metres, the same as in RainShelter.hlsl

    private static readonly int MapId = Shader.PropertyToID("_RainShelter");
    private static readonly int AreaId = Shader.PropertyToID("_RainShelterArea");

    private readonly RenderTexture map;
    private readonly Material material;
    private readonly int pass;
    private readonly CommandBuffer commands = new() { name = "Rain shelter" };
    private readonly List<MeshRenderer> renderers = new();
    private readonly List<Material> materials = new();

    private Vector2 centre;
    private int revision = -1;

    public RainShelter(Material material)
    {
        this.material = material;
        pass = material.FindPass("RainShelter");
        map = new RenderTexture(Pixels, Pixels, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
        {
            name = "Rain shelter", hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
    }

    public void Destroy()
    {
        Shader.SetGlobalVector(AreaId, Vector4.zero);
        commands.Release();
        map.Release();
        Object.Destroy(map);
    }

    // Only needed while it's wet
    public void Update(Vector3 position, World world, IReadOnlyDictionary<int, GameObject> models)
    {
        Vector2 middle = new(Mathf.Round(position.x / Step) * Step, Mathf.Round(position.z / Step) * Step);
        if (map.IsCreated() && revision == world.Revision && centre == middle) return;
        revision = world.Revision;
        centre = middle;

        commands.Clear();
        commands.SetGlobalVector(AreaId, new Vector4(centre.x, centre.y, 1f / Size, 1f));
        commands.SetRenderTarget(map);
        commands.ClearRenderTarget(false, true, Color.clear);
        foreach (Build build in world.BuildInstances.Values)
        {
            if (!IsClose(build) || !models.TryGetValue(build.InstanceID, out GameObject model)) continue;
            model.GetComponentsInChildren(renderers);
            foreach (MeshRenderer renderer in renderers)
            {
                if (!renderer.enabled || renderer.bounds.max.y < LowestRoof) continue;
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++) commands.DrawRenderer(renderer, material, i, pass);
            }
        }
        Graphics.ExecuteCommandBuffer(commands);
        Shader.SetGlobalTexture(MapId, map);
    }

    private bool IsClose(Build build)
    {
        const float reach = Size * 0.5f + 5f;   // some machines stick out a bit
        return build.Position.x < centre.x + reach && build.Position.x + build.Size.x > centre.x - reach &&
            build.Position.y < centre.y + reach && build.Position.y + build.Size.y > centre.y - reach;
    }
}
