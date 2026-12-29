using UnityEngine;

// Dust along the bottom of buildings that are placed or deleted. One particle system for all of it.
public class DustPuffs
{
    private const float BigSize = 12f;   // metres, from here on the clouds don't get bigger
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    private static readonly int XRayFadeId = Shader.PropertyToID("_XRayFade");

    private readonly ParticleSystem system;
    private readonly Material material;

    public DustPuffs(Material smoke, Transform parent)
    {
        material = new Material(smoke);
        material.SetFloat(SoftnessId, 0.25f);   // it lies on the ground, so it would fade out against that
        material.SetFloat(XRayFadeId, 0f);        // it answers a click, so it stays visible there

        GameObject holder = new("Dust");
        holder.transform.SetParent(parent, false);
        holder.SetActive(false);   // or it starts before it is set up
        system = holder.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = system.main;
        main.loop = true;          // it always runs, but only Emit makes particles
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 800;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        // Shoots out, then hangs there while it spreads
        ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 0.2f;
        limit.dampen = 0.09f;
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.35f, 0f, 2.5f), new Keyframe(1f, 1f, 0.2f, 0f)));

        // The smoke shader takes this as its age, and thins it out from 1 to 0
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        // The texture has four clouds, and every particle keeps one of them
        ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        sheet.frameOverTime = 0f;

        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.maxParticleSize = 2f;
        holder.SetActive(true);
        system.Play();
    }

    public void Destroy() => Object.Destroy(material);

    public void SetOpacity(float opacity) => material.SetFloat(OpacityId, opacity);

    // Around the sides of a box on the ground. A count below 1 is a chance.
    public void Emit(Vector2 min, Vector2 size, float count, float strength, Color color)
    {
        int whole = Mathf.FloorToInt(count + Random.value);
        float around = 2f * (size.x + size.y), big = Mathf.Clamp01(Mathf.Sqrt(size.x * size.y) / BigSize);
        color.a = 1f;
        for (int i = 0; i < whole; i++)
        {
            Vector2 point = GetEdgePoint(size, (i + Random.value) / whole * around, out Vector2 outward);
            Vector2 push = (outward + Random.insideUnitCircle * 0.5f) *
                (Random.Range(1.5f, 5f) * Mathf.Lerp(0.6f, 1.4f, big) * strength);

            system.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(min.x + point.x, Random.Range(0.25f, 0.5f), min.y + point.y),
                velocity = new Vector3(push.x, Random.Range(0.1f, 0.5f), push.y),
                startSize = Random.Range(1.2f, 2.2f) * Mathf.Lerp(0.8f, 1.8f, big) * strength,
                startLifetime = Random.Range(0.6f, 1f) * Mathf.Lerp(0.8f, 1.4f, big) * strength,
                rotation = Random.Range(0f, 360f),
                startColor = color
            }, 1);
        }
    }

    // Walks around the box, starting at its bottom left corner
    private static Vector2 GetEdgePoint(Vector2 size, float along, out Vector2 outward)
    {
        outward = Vector2.down;
        if (along < size.x) return new Vector2(along, 0f);
        along -= size.x;
        outward = Vector2.right;
        if (along < size.y) return new Vector2(size.x, along);
        along -= size.y;
        outward = Vector2.up;
        if (along < size.x) return new Vector2(along, size.y);
        outward = Vector2.left;
        return new Vector2(0f, Mathf.Min(along - size.x, size.y));
    }
}
