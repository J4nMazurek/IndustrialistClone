using System;
using UnityEngine;
using UnityEngine.Serialization;

// How the models of the machines move. On "Machine animations" in the Hierarchy.
[Serializable]
public class AnimationSettings
{
    [Tooltip("Seconds without work before a machine slows down or goes dark. Steam comes in bursts, so not too short.")]
    [Min(0f)] public float OffDelay = 1.5f;
    [Tooltip("How fast big wheels and wind turbines still turn with hardly any power or wind. 1 = normal speed.")]
    [Range(0f, 1f)] public float SlowestTurning = 0.35f;
    [Tooltip("How much the level of a battery, a silo or a tank can change per second. 1 = from empty to full.")]
    [FormerlySerializedAs("BatterySpeed")]
    [Min(0.01f)] public float LevelSpeed = 0.5f;
    [Tooltip("Seconds a solar panel takes to turn from sunrise to sunset when it has to catch up.")]
    [Min(0.1f)] public float SolarTurnTime = 8f;
    [Tooltip("Steps from sunrise to sunset. A panel costs nothing between two steps.")]
    [Range(10, 5000)] public int SolarSteps = 500;

    [Header("The breakers of the Power Control")]
    [Tooltip("Degrees an arm turns to get down on the bar.")]
    public float BreakerTurn = 52f;
    [Min(0.05f)] public float BreakerTime = 0.4f;

    [Header("Valves, meters and other pipe fixtures. The degrees their parts turn")]
    [Tooltip("From open to closed.")]
    public float HandleTurn = 90f;
    [Tooltip("From empty to as much as the pipe can move.")]
    public float NeedleTurn = 240f;
    [Tooltip("From closed to open.")]
    public float FlapTurn = 55f;
    [Tooltip("Per second, at the most the pipe can move.")]
    public float SpinnerSpeed = 360f;
    [Tooltip("How quickly the parts follow. Higher = quicker.")]
    [Min(0.1f)] public float FixtureSpeed = 6f;
}
