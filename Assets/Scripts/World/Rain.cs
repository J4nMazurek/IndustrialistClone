using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The rain around the camera and the wet ground. The shaders move the drops, so it costs the same however hard it rains.
public class Rain
{
    private const int Drops = 5000;
    private const float DryTime = 60f, WetTime = 25f;   // seconds
    private const float HighFrom = 10f, HighTo = 40f;   // metres, where the rain changes from around you to below you

    private static readonly int AmountId = Shader.PropertyToID("_RainAmount");
    private static readonly int WetId = Shader.PropertyToID("_RainWet");
    private static readonly int CentreId = Shader.PropertyToID("_RainCentre");
    private static readonly int SizeId = Shader.PropertyToID("_RainSize");
    private static readonly int DropId = Shader.PropertyToID("_RainDrop");
    private static readonly int ColorId = Shader.PropertyToID("_RainColor");

    private readonly GameObject root;
    private readonly Mesh dropMesh, groundMesh;
    private readonly Renderer drops, ground;
    private readonly RainShelter shelter;
    private float wet;

    public Rain(Material dropMaterial, Material groundMaterial)
    {
        root = new GameObject("Rain");
        drops = Add("Drops", dropMesh = CreateDrops(), dropMaterial);
        ground = Add("Wet ground", groundMesh = CreateGround(), groundMaterial);
        shelter = new RainShelter(groundMaterial);
    }

    public void Destroy()
    {
        shelter.Destroy();
        Object.Destroy(root);
        Object.Destroy(dropMesh);
        Object.Destroy(groundMesh);
    }

    // shown = 0 hides it, for the x-ray view
    public void Update(Camera camera, Weather weather, float shown, Color light, float deltaTime,
        World world, IReadOnlyDictionary<int, GameObject> models)
    {
        wet = weather.Rain > 0.02f
            ? Mathf.MoveTowards(wet, 1f, deltaTime / WetTime * (0.3f + weather.Rain))
            : Mathf.MoveTowards(wet, 0f, deltaTime / DryTime);

        float amount = weather.Rain * shown;
        drops.enabled = amount > 0.001f;
        ground.enabled = wet * shown > 0.001f;
        if (!ground.enabled) return;
        shelter.Update(camera.transform.position, world, models);

        // From above it covers what is in view, right over the factory
        Vector3 position = camera.transform.position;
        float high = Mathf.InverseLerp(HighFrom, HighTo, position.y);
        float view = 2f * Mathf.Max(0f, position.y) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);   // metres
        float width = Mathf.Lerp(26f, view * camera.aspect * 1.15f, high);
        position.y = Mathf.Lerp(position.y, 8f, high);
        float slant = Mathf.Lerp(0.04f, 0.4f, weather.Wind) + 0.15f * high;

        Shader.SetGlobalFloat(AmountId, amount);
        Shader.SetGlobalFloat(WetId, wet * shown);
        Shader.SetGlobalVector(CentreId, position);
        Shader.SetGlobalVector(SizeId, new Vector4(width, 16f, width, high));
        // Length, half width, how far it leans, strength
        Shader.SetGlobalVector(DropId, new Vector4(Mathf.Lerp(0.5f, view * 0.035f, high),
            Mathf.Lerp(0.004f, view * 0.0006f, high), slant, Mathf.Lerp(0.34f, 0.13f, high)));
        Shader.SetGlobalColor(ColorId, light);
    }

    private Renderer Add(string name, Mesh mesh, Material material)
    {
        GameObject part = new(name);
        part.transform.SetParent(root.transform, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.enabled = false;
        return renderer;
    }

    // Every drop is one quad, with a place between 0 and 1 in the box around the camera
    private static Mesh CreateDrops()
    {
        Vector3[] places = new Vector3[Drops * 4];
        Vector3[] corners = new Vector3[Drops * 4];   // side, along, and which drops come first when it starts
        int[] triangles = new int[Drops * 6];
        System.Random random = new(1);
        for (int i = 0; i < Drops; i++)
        {
            Vector3 place = new((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            for (int j = 0; j < 4; j++)
            {
                places[i * 4 + j] = place;
                corners[i * 4 + j] = new Vector3(j % 2 * 2 - 1, j / 2, i / (float)Drops);
            }
            int first = i * 4, next = i * 6;
            triangles[next] = first;
            triangles[next + 1] = triangles[next + 4] = first + 1;
            triangles[next + 2] = triangles[next + 3] = first + 2;
            triangles[next + 5] = first + 3;
        }
        return Create("Rain drops", places, corners, triangles);
    }

    private static Mesh CreateGround()
    {
        Vector3[] corners = { new(-1, 0, -1), new(1, 0, -1), new(-1, 0, 1), new(1, 0, 1) };
        return Create("Wet ground", corners, new Vector3[4], new[] { 0, 2, 1, 1, 2, 3 });
    }

    private static Mesh Create(string name, Vector3[] vertices, Vector3[] corners, int[] triangles)
    {
        Mesh mesh = new() { name = name, vertices = vertices, triangles = triangles };
        mesh.SetUVs(0, corners);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);   // the shader puts it around the camera
        mesh.UploadMeshData(true);
        return mesh;
    }
}
