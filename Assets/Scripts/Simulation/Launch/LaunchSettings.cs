using System;
using UnityEngine;

// The rules of a launch. On the task asset of the Launch Complex.
[Serializable]
public class LaunchSettings
{
    public LaunchPaySettings Pay = new();
    public LaunchTimes Times = new();
    public LaunchCountSettings Count = new();
    public LaunchDeskSettings Desks = new();
    public LaunchTankSettings Tanks = new();
    public LaunchWindSettings Wind = new();
    public LaunchFlightSettings Flight = new();
    public HandControlSettings Hands = new() { WaitTime = 60f };
}

[Serializable]
public class LaunchPaySettings
{
    [Tooltip("Money for every launch.")]
    [Min(0)] public int Pays = 4500000;
    [Tooltip("The extra for one by hand, 0.15 = 15 %.")]
    [Range(0f, 1f)] public float ExtraByHand = 0.15f;
}

// Where things happen in the clip of the model, which is one job
[Serializable]
public class LaunchTimes
{
    [Tooltip("Second of the clip in which the tanks start to fill.")]
    public float FillsFrom = 60f;
    [Tooltip("In which they are full. The count starts there.")]
    public float FullAt = 76f;
    [Tooltip("In which the rocket leaves the ground.")]
    public float LiftOffAt = 94.2f;
}

// All in seconds on the clock before lift-off. Down to Button it runs faster than a real one.
[Serializable]
public class LaunchCountSettings
{
    [Tooltip("Where the clock starts, 600 = T-10:00.")]
    public float From = 600f;
    [Tooltip("By hand it waits here until every desk said GO.")]
    public float Desks = 300f;
    [Tooltip("By hand it waits here for the key.")]
    public float Key = 60f;
    [Tooltip("By hand it waits here for the button. From here a second is a second.")]
    public float Button = 10f;
    public float Water = 8f;
    public float Arms = 6f;
    [Tooltip("The engines start. A hold is possible until then.")]
    public float Engines = 3f;
    public float Thrust = 1f;
    [Tooltip("By hand only: the chance that an arm stays where it is, so the computer stops the count.")]
    [Range(0f, 1f)] public float ArmStays = 0.04f;
    [Tooltip("By hand only: the chance that an engine is too weak, so the computer stops the count.")]
    [Range(0f, 1f)] public float LowThrust = 0.04f;
    [Tooltip("Seconds in which everything goes back to the start of the count after that.")]
    [Min(0.1f)] public float BackTime = 5f;
    [Tooltip("Seconds the alarms for that stay on.")]
    [Min(0f)] public float TroubleFor = 15f;
    [Tooltip("Seconds the alarm for a key that is turned too early stays on.")]
    [Min(0f)] public float TooEarlyFor = 6f;
}

[Serializable]
public class LaunchDeskSettings
{
    [Tooltip("Seconds a desk needs for its answer.")]
    public Vector2 AnswersIn = new(0.8f, 2f);
    [Tooltip("The chance that there is a ship in the way.")]
    [Range(0f, 1f)] public float ShipInTheWay = 0.25f;
    [Tooltip("Seconds until it is gone.")]
    [Min(0f)] public float ShipLeavesIn = 15f;
    [Tooltip("The chance that an arm is still locked. The second time it never is.")]
    [Range(0f, 1f)] public float ArmLocked = 0.2f;
}

[Serializable]
public class LaunchTankSettings
{
    [Tooltip("Normal pressure in bar.")]
    public Vector2 Hydrogen = new(2.2f, 2.8f), Oxygen = new(2.4f, 3f);
    [Tooltip("By hand only: the chance that the pressure in one of them is too high for a while.")]
    [Range(0f, 1f)] public float TooHigh = 0.2f;
    [Tooltip("Seconds that lasts.")]
    [Min(0f)] public float TooHighFor = 20f;
}

// At the top of the tower, in m/s
[Serializable]
public class LaunchWindSettings
{
    [Tooltip("More than this is too strong to launch by hand.")]
    public float Most = 15f;
    [Tooltip("In a storm, without the gusts. It has to be below the most, or there is no lull to wait for.")]
    public float InStorm = 13.5f;
    public float Gusts = 3.5f;
    [Tooltip("Seconds from one gust to the next.")]
    [Min(1f)] public float GustTime = 14f;
}

// After the launch, in seconds since lift-off
[Serializable]
public class LaunchFlightSettings
{
    public float StageAway = 20f;
    public float Orbit = 40f;
    [Tooltip("The big screen goes back to the next rocket.")]
    public float ShownFor = 52f;
    [Tooltip("km and m/s of the orbit.")]
    public float Height = 400f, Speed = 7700f;

    public float GetHeight(float time) => Height * Mathf.Sin(Mathf.Clamp01(time / Orbit) * Mathf.PI * 0.5f) * Mathf.Clamp01(time / Orbit * 1.5f);
    public float GetSpeed(float time) => Speed * Mathf.Pow(Mathf.Clamp01(time / Orbit), 1.4f);

    [Header("What you feel and hear of it, in seconds")]
    [Tooltip("Until the engines have all of their power.")]
    [Min(0.1f)] public float EnginesRise = 1.6f;
    [Tooltip("Until the rocket is so high that the ground doesn't shake anymore.")]
    [Min(0.1f)] public float LeavesView = 12f;
    [Tooltip("The sound comes this much after the fire.")]
    [Min(0f)] public float SoundDelay = 0.7f;
    [Tooltip("Until the sound has rolled away.")]
    [Min(0.1f)] public float SoundFades = 20f;
}
