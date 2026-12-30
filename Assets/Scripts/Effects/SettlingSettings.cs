using System;
using UnityEngine;

// The little drop of a building that was just placed. On "Placement effects" in the Hierarchy.
[Serializable]
public class SettlingSettings
{
    [Tooltip("Seconds. 0 = no drop.")]
    [Min(0f)] public float Time = 0.15f;
    [Tooltip("Metres a building of 1 x 1 drops.")]
    [Min(0f)] public float SmallestHeight = 0.04f;
    [Tooltip("Metres a building of the biggest size drops.")]
    [Min(0f)] public float BiggestHeight = 0.1f;
    [Tooltip("Metres along a side.")]
    [Min(1.1f)] public float BiggestSize = 15f;
    [Min(0)] public int MostAtOnce = 200;

    public float GetHeight(float length) =>
        Mathf.Lerp(SmallestHeight, BiggestHeight, Mathf.InverseLerp(1f, BiggestSize, length));
}
