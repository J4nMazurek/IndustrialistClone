using System;
using UnityEngine;

// How the contents of the pipes move and look in the x-ray view. On "X-ray view" in the Hierarchy.
[Serializable]
public class PipeContentsSettings
{
    [Header("Speed in cells per second")]
    [Min(0.01f)] public float SlowestSpeed = 0.4f;
    [Min(0.01f)] public float FastestSpeed = 2f;
    [Tooltip("From this many per second on it is at the fastest speed.")]
    [Min(1f)] public float FullRate = 1000f;
    [Tooltip("Higher = follows changes more suddenly.")]
    [Min(0.1f)] public float SpeedSmoothing = 3f;
    [Tooltip("For the last bit to the middle of the cells, where items always stop.")]
    [Min(0.01f)] public float StoppingSpeed = 0.5f;

    [Header("Measuring")]
    [Tooltip("Seconds. Machines hand things over in bursts, so it counts for at least this long.")]
    [Min(0.1f)] public float ShortestCount = 1f;
    [Tooltip("Seconds between two bursts that still count as one flow.")]
    [Min(1.5f)] public float LongestWait = 20f;
    [Tooltip("How quickly the shown amounts follow the real ones. Higher = more suddenly.")]
    [Min(0.1f)] public float AmountSmoothing = 0.8f;

    [Header("Contents")]
    [Tooltip("Seconds for something to appear or go away.")]
    [Min(0.01f)] public float AppearTime = 0.35f;
    [Tooltip("The part of the cells with an item when there is almost nothing inside.")]
    [Range(0f, 1f)] public float LeastItems = 0.25f;
    [Tooltip("Seconds between two changes of which items to show.")]
    [Min(0f)] public float ChooseInterval = 0.2f;
    [Tooltip("The thickness of a fluid when there is almost nothing inside, compared to a full pipe.")]
    [Range(0f, 1f)] public float LeastFluid = 0.35f;
    [Tooltip("How quickly a fluid changes colour. Higher = more suddenly.")]
    [Min(0.1f)] public float ColorSmoothing = 5f;
    [Tooltip("°C below and above the point where a fluid is hot. In between its colour blends.")]
    [Min(0.01f)] public float HotColorRange = 5f;
}
