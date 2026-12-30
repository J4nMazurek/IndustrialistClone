using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Keeps the rain out from under roofs. Sits on "Rain shelter", below "Rain".
// It is a map of how high the machines around the camera are, seen from straight above. The rain shaders look in it
// for a roof over a drop or a spot on the ground (RainShelter.hlsl). It is only drawn again when something is
// built or the camera gets close to its edge.
public class RainShelter : MonoBehaviour
{
    private const string PassName = "RainShelter";
    private const float LongestOverhang = 5f;   // metres some machines stick out of their cells

    private static readonly int MapId = Shader.PropertyToID("_RainShelter");
    private static readonly int AreaId = Shader.PropertyToID("_RainShelterArea");

    [SerializeField] private WorldController worldController;
    [Tooltip("A material with the pass that draws the map: the one of the wet ground.")]
    [SerializeField] private Material mapMaterial;
    [Tooltip("Metres that the map covers.")]
    [SerializeField, Min(10f)] private float size = 160f;
    [Tooltip("Metres that the map moves at a time.")]
    [SerializeField, Min(1f)] private float step = 32f;
    [Tooltip("Metres. Anything lower doesn't keep the ground dry.")]
    [SerializeField, Min(0.1f)] private float lowestRoof = 1f;
    [Tooltip("Pixels along a side of the map. More gives sharper edges. Takes effect when the game starts.")]
    [SerializeField, Range(128, 4096)] private int resolution = 1024;

    private readonly List<MeshRenderer> renderers = new();
    private readonly List<Material> materials = new();
    private RenderTexture map;
    private CommandBuffer commands;
    private int pass;
    private Vector2 center;
    private int shownRevision = -1;   // of the world

    private void Awake()
    {
        pass = mapMaterial.FindPass(PassName);
        commands = new CommandBuffer { name = "Rain shelter" };
        map = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
        {
            name = "Rain shelter",
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    private void OnDestroy()
    {
        Shader.SetGlobalVector(AreaId, Vector4.zero);
        commands.Release();
        map.Release();
        Destroy(map);
    }

    // Only needed while it's wet, so Rain calls it
    public void Refresh(Vector3 cameraPosition)
    {
        Vector2 newCenter = new(RoundToStep(cameraPosition.x), RoundToStep(cameraPosition.z));
        int revision = worldController.World.Revision;
        if (map.IsCreated() && shownRevision == revision && center == newCenter) return;

        shownRevision = revision;
        center = newCenter;
        DrawMap();
    }

    private float RoundToStep(float position) => Mathf.Round(position / step) * step;

    private void DrawMap()
    {
        commands.Clear();
        commands.SetGlobalVector(AreaId, new Vector4(center.x, center.y, 1f / size, lowestRoof));
        commands.SetRenderTarget(map);
        commands.ClearRenderTarget(false, true, Color.clear);
        foreach (Build build in worldController.World.Builds.Values)
            if (IsOnMap(build) && worldController.Models.TryGetModel(build.InstanceID, out GameObject model)) Draw(model);

        Graphics.ExecuteCommandBuffer(commands);
        Shader.SetGlobalTexture(MapId, map);
    }

    private void Draw(GameObject model)
    {
        model.GetComponentsInChildren(renderers);
        foreach (MeshRenderer part in renderers)
        {
            if (!part.enabled || part.bounds.max.y < lowestRoof) continue;
            part.GetSharedMaterials(materials);
            for (int i = 0; i < materials.Count; i++) commands.DrawRenderer(part, mapMaterial, i, pass);
        }
    }

    private bool IsOnMap(Build build)
    {
        float reach = size * 0.5f + LongestOverhang;
        Vector2 min = build.Position;
        Vector2 max = min + build.Size;
        return min.x < center.x + reach && max.x > center.x - reach && min.y < center.y + reach && max.y > center.y - reach;
    }
}
