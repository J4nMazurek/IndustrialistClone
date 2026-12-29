using System.Collections.Generic;
using UnityEngine;

// Smoke, steam, dust, sparks and firelight of the machines that are working. All clouds are one particle system and
// all sparks another, and there is a fixed number of lights, so a big factory doesn't cost much more than a small one.
public class BuildEffects
{
    private const int MaxClouds = 2500, MaxSparks = 600, MaxLights = 24;
    private const float SearchTime = 0.25f;    // seconds between two looks at what is close enough to show
    private const float Reach = 160f;          // metres in first person
    private const float FadeTime = 0.6f;       // seconds for a light to go on or off
    private const float TopDownOpacity = 0.55f;   // smoke shouldn't hide the factory while building

    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    private class Source
    {
        public BuildAnimator Animator;
        public BuildEffect Effect;
        public Transform Point;
        public float Waiting;   // parts of a particle that still have to come out
        public float Distance;
        public bool IsNear;
        public int Light = -1;
    }

    private class Lamp
    {
        public Light Light;
        public Source Source;
        public float Strength;   // 0 to 1, fades
    }

    private readonly Dictionary<int, Source[]> sources = new();   // by instance ID
    private readonly List<Source> near = new();
    private readonly List<Source> nearLights = new();
    private readonly Lamp[] lamps = new Lamp[MaxLights];
    private readonly GameObject root = new("Effects");
    private readonly ParticleSystem clouds, sparks;
    private readonly Material cloudMaterial;
    private float searchTimer;
    private float opacity = 1f;

    public BuildEffects(Material smoke, Material spark)
    {
        cloudMaterial = new Material(smoke);   // its own copy, because the opacity changes
        clouds = CreateClouds(cloudMaterial);
        sparks = CreateSparks(spark);

        for (int i = 0; i < lamps.Length; i++)
        {
            Light light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(root.transform);
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.enabled = false;
            lamps[i] = new Lamp { Light = light };
        }
    }

    public void Destroy()
    {
        Object.Destroy(root);
        Object.Destroy(cloudMaterial);
    }

    public void Add(Build build, GameObject model, BuildAnimator animator)
    {
        BuildEffect[] effects = build.Definition.Effects;
        if (animator == null || effects == null || effects.Length == 0) return;

        Transform[] parts = model.GetComponentsInChildren<Transform>(true);
        List<Source> found = new();
        foreach (BuildEffect effect in effects)
        {
            Transform point = System.Array.Find(parts, part => part.name == effect.Point);
            if (point) found.Add(new Source { Animator = animator, Effect = effect, Point = point, Waiting = Random.value });
            else Debug.LogWarning($"{build.Definition.name} has no point {effect.Point} in its model.", build.Definition);
        }
        sources[build.InstanceID] = found.ToArray();
    }

    // What already came out just drifts away
    public void Remove(int instanceID)
    {
        if (!sources.Remove(instanceID, out Source[] gone)) return;
        foreach (Source source in gone)
        {
            near.Remove(source);
            nearLights.Remove(source);
            if (source.Light >= 0) SwitchOff(lamps[source.Light]);
        }
    }

    // Call it after the animations. The wind goes from 0 to 1.
    public void Update(float deltaTime, Camera camera, bool isTopDown, float wind)
    {
        if (deltaTime <= 0f || !camera) return;

        opacity = Mathf.MoveTowards(opacity, isTopDown ? TopDownOpacity : 1f, deltaTime);
        cloudMaterial.SetFloat(OpacityId, opacity);
        SetWind(wind);

        searchTimer -= deltaTime;
        if (searchTimer <= 0f)
        {
            searchTimer = SearchTime;
            FindNear(camera, isTopDown);
        }

        // With too many of them each gets a little thinner, so none is missing
        float wanted = 0f;
        foreach (Source source in near)
            if (IsCloud(source.Effect.Kind) && IsOut(source)) wanted += GetRate(source) * GetLife(source.Effect);
        float share = Mathf.Min(1f, MaxClouds * 0.9f / Mathf.Max(1f, wanted));

        foreach (Source source in near)
        {
            if (!IsOut(source)) continue;
            source.Waiting += GetRate(source) * deltaTime * (IsCloud(source.Effect.Kind) ? share : 1f);
            for (int most = 8; source.Waiting >= 1f && most > 0; source.Waiting--, most--) Emit(source);
            source.Waiting = Mathf.Min(source.Waiting, 1f);
        }
        UpdateLights(deltaTime);
    }

    private static bool IsCloud(EffectKind kind) => kind is EffectKind.Smoke or EffectKind.Steam or EffectKind.Dust;

    private static bool IsOut(Source source)
    {
        BuildEffect effect = source.Effect;
        if (!source.Animator.IsWorking) return false;
        if (effect.From <= 0f && effect.To >= 1f) return true;
        float part = source.Animator.JobPart;
        return source.Animator.Speed > 0f && part >= effect.From && part <= effect.To;
    }

    // Per second. A machine with too little power makes less.
    private static float GetRate(Source source)
    {
        float speed = Mathf.Lerp(0.3f, 1f, source.Animator.Speed);
        return speed * source.Effect.Kind switch
        {
            // Narrow chimneys need more of them, or the smoke falls apart into separate balls
            EffectKind.Smoke => 6f + 3f / Mathf.Max(source.Effect.Size, 0.5f),
            EffectKind.Steam => 5f + 2f / Mathf.Max(source.Effect.Size, 0.4f),
            EffectKind.Dust => 7f,
            EffectKind.Sparks => 45f,
            EffectKind.Embers => 1.6f,
            _ => 0f
        };
    }

    // Seconds. Wide chimneys have bigger clouds that last longer.
    private static float GetLife(BuildEffect effect) => effect.Kind switch
    {
        EffectKind.Smoke => 4.5f + Mathf.Min(effect.Size, 4f) * 1.8f,
        EffectKind.Steam => 1.9f + Mathf.Min(effect.Size, 6f) * 1.5f,
        EffectKind.Dust => 2.2f,
        _ => 1f
    };

    private void Emit(Source source)
    {
        BuildEffect effect = source.Effect;
        float size = effect.Size;
        Vector3 position = source.Point.position;
        Vector3 aside = Random.insideUnitSphere;
        aside.y = 0f;
        float vary = Random.Range(0.8f, 1.2f);
        ParticleSystem.EmitParams part = new() { startLifetime = GetLife(effect) * vary, startColor = effect.Color };

        switch (effect.Kind)
        {
            case EffectKind.Smoke:
            case EffectKind.Steam:
                part.position = position + aside * (size * 0.25f);
                part.startSize = (size * 1.35f + 0.25f) * vary;
                part.velocity = Vector3.up * ((0.8f + Mathf.Sqrt(size) * 0.8f) * vary) + aside * (0.12f + size * 0.05f);
                break;
            case EffectKind.Dust:
                part.position = position + aside * (size * 0.5f);
                part.startSize = size * vary;
                part.velocity = Vector3.up * (0.35f * vary) + aside * 0.7f;
                break;
            case EffectKind.Sparks:
                part.position = position;
                part.velocity = Random.onUnitSphere * Random.Range(0.8f, 3f) + Vector3.up * 1.2f;
                part.startSize = 0.035f * size * vary;
                part.startLifetime = Random.Range(0.25f, 0.7f);
                break;
            case EffectKind.Embers:
                part.position = position + aside * (size * 0.4f);
                part.velocity = Vector3.up * Random.Range(1.2f, 2.2f) + aside * 0.4f;
                part.startSize = 0.035f * vary;
                part.startLifetime = Random.Range(0.8f, 1.8f);
                break;
        }

        if (IsCloud(effect.Kind))
        {
            part.rotation = Random.Range(0f, 360f);
            part.angularVelocity = Random.Range(-14f, 14f);
            clouds.Emit(part, 1);
        }
        else sparks.Emit(part, 1);
    }

    // The top-down camera is far up with a narrow view, so there the distance is to the middle of what it shows
    private void FindNear(Camera camera, bool isTopDown)
    {
        Vector3 center = camera.transform.position;
        float reach = Reach;
        if (isTopDown)
        {
            reach = center.y * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * (camera.aspect + 0.5f) + 10f;
            center.y = 0f;
        }

        near.Clear();
        nearLights.Clear();
        foreach (Source[] all in sources.Values)
            foreach (Source source in all)
            {
                source.Distance = Vector3.Distance(center, source.Point.position);
                source.IsNear = source.Distance < reach;
                if (source.IsNear) (source.Effect.Kind == EffectKind.Light ? nearLights : near).Add(source);
            }
        nearLights.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        ShareLights();
    }

    // The closest machines that are working get the lights. One that is taken away fades out first.
    private void ShareLights()
    {
        int left = MaxLights;
        foreach (Source source in nearLights)
        {
            bool wins = left > 0 && source.Animator.IsWorking;
            if (wins) left--;
            source.IsNear = wins;
        }
        foreach (Source source in nearLights)
        {
            if (!source.IsNear || source.Light >= 0) continue;
            int free = System.Array.FindIndex(lamps, static lamp => lamp.Source == null);
            if (free < 0) break;   // one is still fading out, so try again soon
            source.Light = free;
            lamps[free].Source = source;
            lamps[free].Light.color = source.Effect.Color;
            lamps[free].Light.range = source.Effect.Size;
            lamps[free].Light.enabled = true;
        }
    }

    private void UpdateLights(float deltaTime)
    {
        // In bright sun a real fire hardly lights the ground
        float dark = RenderSettings.sun ? Mathf.Lerp(1f, 0.3f, RenderSettings.sun.intensity / 2f) : 1f;
        for (int i = 0; i < lamps.Length; i++)
        {
            Lamp lamp = lamps[i];
            Source source = lamp.Source;
            if (source == null) continue;

            bool isOn = source.IsNear && source.Animator.IsWorking;
            lamp.Strength = Mathf.MoveTowards(lamp.Strength, isOn ? 1f : 0f, deltaTime / FadeTime);
            if (lamp.Strength <= 0f && !isOn)
            {
                SwitchOff(lamp);
                continue;
            }

            // Only fire flickers: its red is much stronger than its blue
            float fire = source.Effect.Color.b < 0.4f ? 0.3f : 0f;
            float flicker = 1f - fire * Mathf.PerlinNoise(Time.time * 7f, i * 13.7f);
            lamp.Light.transform.position = source.Point.position;
            lamp.Light.intensity = lamp.Strength * flicker * dark * source.Effect.Size * source.Effect.Size * 0.22f;
        }
    }

    private static void SwitchOff(Lamp lamp)
    {
        if (lamp.Source != null) lamp.Source.Light = -1;
        lamp.Source = null;
        lamp.Strength = 0f;
        lamp.Light.enabled = false;
    }

    // Clouds come out straight up, and the wind only gets hold of them after a moment
    private void SetWind(float wind)
    {
        ParticleSystem.VelocityOverLifetimeModule module = clouds.velocityOverLifetime;
        float speed = Mathf.Lerp(0.3f, 2.4f, wind);
        module.xMultiplier = speed * WindDirection.x;
        module.zMultiplier = speed * WindDirection.y;
    }

    private static readonly Vector2 WindDirection = new Vector2(1f, 0.35f).normalized;

    private ParticleSystem CreateClouds(Material material)
    {
        ParticleSystem system = Create("Clouds", MaxClouds, material, ParticleSystemRenderMode.Billboard);
        system.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;

        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.75f, 0f, 6f), new Keyframe(0.3f, 2.1f, 2.8f, 2.8f), new Keyframe(1f, 3.8f, 1.6f, 0f)));

        // The shader reads the alpha as age
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.35f, 0f), new GradientAlphaKey(0.95f, 0.06f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        AnimationCurve later = new(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(0.5f, 1f, 0f, 0f), new Keyframe(1f, 1f));
        AnimationCurve none = AnimationCurve.Constant(0f, 1f, 0f);
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(1f, later);
        velocity.y = new ParticleSystem.MinMaxCurve(1f, none);
        velocity.z = new ParticleSystem.MinMaxCurve(1f, later);

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.15f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        // Four pictures, and every cloud keeps one of them
        ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 2;
        sheet.frameOverTime = 0f;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        return system;
    }

    private ParticleSystem CreateSparks(Material material)
    {
        ParticleSystem system = Create("Sparks", MaxSparks, material, ParticleSystemRenderMode.Stretch);
        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.velocityScale = 0.03f;
        renderer.lengthScale = 1.2f;

        ParticleSystem.MainModule main = system.main;
        main.gravityModifier = 0.35f;

        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
        return system;
    }

    // It only makes what Emit asks for
    private ParticleSystem Create(string name, int max, Material material, ParticleSystemRenderMode mode)
    {
        GameObject holder = new(name);
        holder.transform.SetParent(root.transform);
        ParticleSystem system = holder.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.playOnAwake = false;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = mode;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        system.Play();
        return system;
    }
}
