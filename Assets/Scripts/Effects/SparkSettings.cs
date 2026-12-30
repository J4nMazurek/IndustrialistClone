using System;
using UnityEngine;
using Random = UnityEngine.Random;

// How sparks (from welding and grinding) or embers (from a fire) leave a machine.
// What they look like is on the particle system "Sparks".
[Serializable]
public class SparkSettings
{
    [Min(0f)] public float PerSecond;
    [Tooltip("Metres across.")]
    [Min(0.001f)] public float Size;
    [Tooltip("Also make them bigger with the size of the effect on the BuildDefinition.")]
    public bool GrowsWithEffect;
    [Tooltip("The shortest and the longest they last, in seconds.")]
    public Vector2 Lifetime;
    [Tooltip("How far from the point they start, compared to the size of the effect.")]
    [Range(0f, 1f)] public float Spread;

    [Header("Speed in metres per second, slowest and fastest")]
    [Tooltip("In any direction.")]
    public Vector2 Burst;
    [Tooltip("Straight up.")]
    public Vector2 Rise;
    [Tooltip("To the sides.")]
    public float Drift;

    public static SparkSettings Sparks => new()
    {
        PerSecond = 45f, Size = 0.035f, GrowsWithEffect = true, Lifetime = new(0.25f, 0.7f), Spread = 0f,
        Burst = new(0.8f, 3f), Rise = new(1.2f, 1.2f), Drift = 0f
    };

    public static SparkSettings Embers => new()
    {
        PerSecond = 1.6f, Size = 0.035f, GrowsWithEffect = false, Lifetime = new(0.8f, 1.8f), Spread = 0.4f,
        Burst = Vector2.zero, Rise = new(1.2f, 2.2f), Drift = 0.4f
    };

    public ParticleSystem.EmitParams CreateParticle(Vector3 position, BuildEffect effect)
    {
        Vector3 aside = Random.insideUnitSphere;
        aside.y = 0f;
        Vector3 burst = Random.onUnitSphere * GetRandom(Burst);

        return new ParticleSystem.EmitParams
        {
            position = position + aside * (effect.Size * Spread),
            velocity = burst + Vector3.up * GetRandom(Rise) + aside * Drift,
            startSize = Size * (GrowsWithEffect ? effect.Size : 1f) * Random.Range(0.8f, 1.2f),
            startLifetime = GetRandom(Lifetime),
            startColor = effect.Color
        };
    }

    private static float GetRandom(Vector2 range) => Random.Range(range.x, range.y);
}
