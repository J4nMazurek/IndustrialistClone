using System;
using UnityEngine;
using Random = UnityEngine.Random;

// How smoke, steam or dust leaves a machine. "Size" in the names is the size of the opening it comes out of,
// which is set for every machine on its BuildDefinition. What a cloud looks like after that is on the
// particle system "Clouds".
[Serializable]
public class CloudSettings
{
    private const float LeastPush = 0.1f;   // some clouds stay behind, so what is blown away has no gap in it

    [Header("How many")]
    [Tooltip("Clouds per second. With many machines in view, all of them make less once the particle system \"Clouds\" " +
        "gets near its Max Particles.")]
    [Min(0f)] public float PerSecond;
    [Tooltip("Extra clouds per second for an opening of 1 metre, more for a smaller one. " +
        "Narrow chimneys need them, or the smoke falls apart into separate balls.")]
    [Min(0f)] public float ExtraForNarrow;
    [Tooltip("Openings narrower than this, in metres, get no more extra clouds.")]
    [Min(0.05f)] public float Narrowest;

    [Tooltip("Extra clouds for every metre that the opening moves, for the trail behind a rocket.")]
    [Min(0f)] public float PerMetre;

    [Header("How long they last")]
    [Tooltip("Seconds.")]
    [Min(0.1f)] public float Lifetime;
    [Tooltip("Extra seconds for every metre the opening is wide.")]
    [Min(0f)] public float LifetimePerSize;
    [Tooltip("Openings wider than this, in metres, get no more extra seconds.")]
    [Min(0f)] public float Widest;

    [Header("Size")]
    [Tooltip("How big a cloud is, compared to the opening.")]
    [Min(0f)] public float SizeOfOpening;
    [Tooltip("Metres on top of that.")]
    [Min(0f)] public float ExtraSize;
    [Tooltip("How far from the middle of the opening it starts. 0.5 = up to the edge.")]
    [Range(0f, 1f)] public float Spread;

    [Header("Speed in metres per second")]
    [Tooltip("Straight up.")]
    public float Rise;
    [Tooltip("Extra for a bigger opening.")]
    public float RisePerSize;
    [Tooltip("To the sides.")]
    public float Drift;
    [Tooltip("Extra for every metre the opening is wide.")]
    public float DriftPerSize;

    public static CloudSettings Smoke => new()
    {
        PerSecond = 6f, ExtraForNarrow = 3f, Narrowest = 0.5f,
        Lifetime = 4.5f, LifetimePerSize = 1.8f, Widest = 4f,
        SizeOfOpening = 1.35f, ExtraSize = 0.25f, Spread = 0.25f,
        Rise = 0.8f, RisePerSize = 0.8f, Drift = 0.12f, DriftPerSize = 0.05f
    };

    public static CloudSettings Steam => new()
    {
        PerSecond = 5f, ExtraForNarrow = 2f, Narrowest = 0.4f,
        Lifetime = 1.9f, LifetimePerSize = 1.5f, Widest = 6f,
        SizeOfOpening = 1.35f, ExtraSize = 0.25f, Spread = 0.25f,
        Rise = 0.8f, RisePerSize = 0.8f, Drift = 0.12f, DriftPerSize = 0.05f
    };

    public static CloudSettings Dust => new()
    {
        PerSecond = 7f, ExtraForNarrow = 0f, Narrowest = 0.5f,
        Lifetime = 2.2f, LifetimePerSize = 0f, Widest = 0f,
        SizeOfOpening = 1f, ExtraSize = 0f, Spread = 0.5f,
        Rise = 0.35f, RisePerSize = 0f, Drift = 0.7f, DriftPerSize = 0f
    };

    // The wall of smoke under a rocket: huge clouds that roll away over the ground and hang there
    public static CloudSettings Blast => new()
    {
        PerSecond = 10f, ExtraForNarrow = 0f, Narrowest = 1f, PerMetre = 0.8f,
        Lifetime = 17f, LifetimePerSize = 0.7f, Widest = 6f,
        SizeOfOpening = 0.9f, ExtraSize = 0f, Spread = 0.7f,
        Rise = 0.15f, RisePerSize = 0.12f, Drift = 0.5f, DriftPerSize = 0.1f
    };

    public float GetRate(float size) => PerSecond + ExtraForNarrow / Mathf.Max(size, Narrowest);

    public float GetLifetime(float size) => Lifetime + Mathf.Min(size, Widest) * LifetimePerSize;

    public ParticleSystem.EmitParams CreateParticle(Vector3 position, BuildEffect effect, Vector3 push)
    {
        float size = effect.Size;
        float variation = Random.Range(0.8f, 1.2f);
        Vector3 aside = Random.insideUnitSphere;
        aside.y = 0f;

        return new ParticleSystem.EmitParams
        {
            position = position + aside * (size * Spread),
            velocity = Vector3.up * ((Rise + Mathf.Sqrt(size) * RisePerSize) * variation) + aside * (Drift + size * DriftPerSize) +
                push * Mathf.Lerp(LeastPush, 1f, Mathf.Sqrt(Random.value)),
            startSize = (size * SizeOfOpening + ExtraSize) * variation,
            startLifetime = GetLifetime(size) * variation,
            startColor = effect.Color,
            rotation = Random.Range(0f, 360f),
            angularVelocity = Random.Range(-14f, 14f)
        };
    }
}
