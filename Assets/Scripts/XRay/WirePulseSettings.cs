using System;
using UnityEngine;

// How the pulses in the wires move and look in the x-ray view. On "X-ray view" in the Hierarchy.
[Serializable]
public class WirePulseSettings
{
    [Tooltip("Metres between two pulses.")]
    [Min(0.1f)] public float Spacing = 3f;
    [Tooltip("Metres per second.")]
    [Min(0f)] public float SlowestSpeed = 1.5f;
    [Min(0f)] public float FastestSpeed = 9f;
    [Tooltip("Of all pulses.")]
    [Range(0f, 4f)] public float Brightness = 1f;
    [Tooltip("The part of that brightness with hardly any power.")]
    [Range(0f, 1f)] public float LeastBrightness = 0.3f;
    [Tooltip("kW. With less than this there are no pulses.")]
    [Min(0.01f)] public float LeastPower = 0.5f;
    [Tooltip("kW. From this much on the pulses are the fastest and brightest.")]
    [Min(1f)] public float FullPower = 3160f;
    [Tooltip("How quickly they follow a change in power. Higher = more suddenly.")]
    [Min(0.1f)] public float Smoothing = 6f;
}
