using System.Collections.Generic;
using UnityEngine;

// Smoke, steam, dust and sparks of the machines that are working. Sits on "Machine effects" in the Hierarchy.
// What comes out of a machine and where is on its BuildDefinition, under Effects.
// All clouds are one particle system and all sparks another (the children Clouds and Sparks), so a big factory
// doesn't cost much more than a small one. Their look is set on those particle systems.
[DefaultExecutionOrder(50)]   // after the camera and the animations have moved
public class MachineEffects : MonoBehaviour
{
    private const int MostPerFrame = 8;   // particles of one source, so a hitch doesn't make a burst
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    [SerializeField] private WorldController worldController;
    [SerializeField] private ParticleSystem clouds;
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private MachineLights lights;
    [SerializeField] private MachineLights floodlights;

    [Header("When it shows")]
    [Tooltip("Metres, in first person.")]
    [SerializeField, Min(1f)] private float reach = 160f;
    [SerializeField, Min(0f)] private float searchTime = 0.25f;
    [Tooltip("Thinner smoke from above, so it doesn't hide the factory.")]
    [SerializeField, Range(0f, 1f)] private float topDownOpacity = 0.55f;
    [Tooltip("Metres per second, without wind and in a storm.")]
    [SerializeField] private Vector2 windSpeed = new(0.3f, 2.4f);
    [Tooltip("Share of its smoke that a machine with hardly any power still makes.")]
    [SerializeField, Range(0f, 1f)] private float leastAmount = 0.3f;

    [Header("Kinds")]
    [SerializeField] private CloudSettings smoke = CloudSettings.Smoke;
    [SerializeField] private CloudSettings steam = CloudSettings.Steam;
    [SerializeField] private CloudSettings dust = CloudSettings.Dust;
    [SerializeField] private SparkSettings spark = SparkSettings.Sparks;
    [SerializeField] private SparkSettings ember = SparkSettings.Embers;

    private readonly Dictionary<int, EffectSource[]> sources = new();   // by instance ID
    private readonly List<EffectSource> nearSources = new();
    private readonly List<EffectSource> nearLights = new();
    private readonly List<EffectSource> nearFloodlights = new();
    private Material cloudMaterial;   // a copy, because its opacity changes
    private float opacity = 1f;
    private float nextSearch;

    private void Awake() => cloudMaterial = clouds.GetComponent<ParticleSystemRenderer>().material;

    private void OnDestroy() => Destroy(cloudMaterial);

    // The animator says when the machine works. It is null for buildings that never do.
    public void Add(Build build, GameObject model, BuildAnimator animator)
    {
        BuildEffect[] effects = build.Definition.Effects;
        if (animator == null || effects == null || effects.Length == 0) return;

        Transform[] parts = model.GetComponentsInChildren<Transform>(true);
        List<EffectSource> found = new();
        foreach (BuildEffect effect in effects)
        {
            Transform point = System.Array.Find(parts, part => part.name == effect.Point);
            if (point) found.Add(new EffectSource(animator, effect, point, model.transform.parent.rotation));
            else Debug.LogWarning($"{build.Definition.name} has no point {effect.Point} in its model.", build.Definition);
        }
        sources[build.InstanceID] = found.ToArray();
    }

    // What already came out just drifts away
    public void Remove(int instanceID)
    {
        if (!sources.Remove(instanceID, out EffectSource[] removed)) return;
        foreach (EffectSource source in removed)
        {
            nearSources.Remove(source);
            nearLights.Remove(source);
            nearFloodlights.Remove(source);
            lights.Remove(source);
            floodlights.Remove(source);
        }
    }

    private void LateUpdate()
    {
        Camera view = Camera.main;
        if (Time.deltaTime <= 0f || view == null) return;

        UpdateOpacity();
        BlowClouds(worldController.World.Weather.Wind);
        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + searchTime;
            FindNear(view);
        }
        EmitAll();
    }

    private void UpdateOpacity()
    {
        opacity = Mathf.MoveTowards(opacity, CameraController.IsTopDown ? topDownOpacity : 1f, Time.deltaTime);
        cloudMaterial.SetFloat(OpacityId, opacity);
    }

    // Clouds come out straight up, and the wind only gets hold of them after a moment (the curves on Clouds)
    private void BlowClouds(float wind)
    {
        Vector2 speed = GameRules.Weather.WindDirection.normalized * Mathf.Lerp(windSpeed.x, windSpeed.y, wind);
        ParticleSystem.VelocityOverLifetimeModule velocity = clouds.velocityOverLifetime;
        velocity.xMultiplier = speed.x;
        velocity.zMultiplier = speed.y;
    }

    private void FindNear(Camera view)
    {
        Vector3 center = GetViewCenter(view, out float distance);
        nearSources.Clear();
        nearLights.Clear();
        nearFloodlights.Clear();
        foreach (EffectSource[] machine in sources.Values)
            foreach (EffectSource source in machine)
            {
                source.Distance = Vector3.Distance(center, source.Point.position);
                if (source.Distance >= distance) continue;
                GetNearList(source.Effect.Kind).Add(source);
            }
        lights.GiveTo(nearLights);
        floodlights.GiveTo(nearFloodlights);
    }

    private List<EffectSource> GetNearList(EffectKind kind) => kind switch
    {
        EffectKind.Light => nearLights,
        EffectKind.Floodlight => nearFloodlights,
        _ => nearSources
    };

    // The top-down camera is far up with a narrow view, so there it counts from the middle of what it shows
    private Vector3 GetViewCenter(Camera view, out float distance)
    {
        Vector3 center = view.transform.position;
        distance = reach;
        if (!CameraController.IsTopDown) return center;

        float halfHeight = center.y * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        distance = halfHeight * (view.aspect + 0.5f) + 10f;
        center.y = 0f;
        return center;
    }

    private void EmitAll()
    {
        float cloudShare = GetCloudShare();
        foreach (EffectSource source in nearSources)
        {
            if (!source.IsEmitting) continue;
            float share = IsCloud(source.Effect.Kind) ? cloudShare : 1f;
            source.Waiting += GetRate(source) * share * Time.deltaTime;

            int count = Mathf.Min((int)source.Waiting, MostPerFrame);
            for (int i = 0; i < count; i++) Emit(source);
            source.Waiting = Mathf.Min(source.Waiting - count, 1f);
        }
    }

    // With too many clouds for the particle system, every machine gets a bit fewer. So none goes without.
    private float GetCloudShare()
    {
        float wanted = 0f;
        foreach (EffectSource source in nearSources)
            if (IsCloud(source.Effect.Kind) && source.IsEmitting)
                wanted += GetRate(source) * GetCloud(source.Effect.Kind).GetLifetime(source.Effect.Size);
        return Mathf.Min(1f, clouds.main.maxParticles * 0.9f / Mathf.Max(1f, wanted));
    }

    // Particles per second. A machine with too little power gives off less.
    private float GetRate(EffectSource source)
    {
        BuildEffect effect = source.Effect;
        float rate = IsCloud(effect.Kind) ? GetCloud(effect.Kind).GetRate(effect.Size) : GetSpark(effect.Kind).PerSecond;
        return rate * Mathf.Lerp(leastAmount, 1f, source.Animator.Speed);
    }

    private void Emit(EffectSource source)
    {
        BuildEffect effect = source.Effect;
        Vector3 position = source.Point.position;
        if (IsCloud(effect.Kind)) clouds.Emit(GetCloud(effect.Kind).CreateParticle(position, effect), 1);
        else sparks.Emit(GetSpark(effect.Kind).CreateParticle(position, effect), 1);
    }

    private static bool IsCloud(EffectKind kind) => kind is EffectKind.Smoke or EffectKind.Steam or EffectKind.Dust;

    private CloudSettings GetCloud(EffectKind kind) => kind switch
    {
        EffectKind.Smoke => smoke,
        EffectKind.Steam => steam,
        _ => dust
    };

    private SparkSettings GetSpark(EffectKind kind) => kind == EffectKind.Sparks ? spark : ember;
}
