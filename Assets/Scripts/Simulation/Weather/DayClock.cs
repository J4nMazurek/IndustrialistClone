using UnityEngine;

// The time of day. How long a day is and which part of it is night is in GameRules, normally the nights are short.
// Without a length it is always noon.
public class DayClock
{
    // Seconds for a day and a night, 0 = always noon
    public float Length => GameRules.Day.Minutes * 60f;

    // Stands still at the hour it is. For tests and pictures, together with SetHour.
    public bool IsPaused { get; set; }

    private float time;   // 0 to 1, starts at sunrise

    // The part of the time that the sun is up
    private static float DayPart => 1f - GameRules.Day.NightPart;

    public DayClock() => SetHour(GameRules.Day.StartHour);

    public bool IsRunning => Length > 0f;
    public bool IsNight => IsRunning && time >= DayPart;

    // How much sunlight there is without clouds, 0 to 1. Solar panels and the light in the scene both follow it.
    public float Strength
    {
        get
        {
            if (!IsRunning) return 1f;
            if (IsNight) return 0f;
            return Mathf.Min(1f, Mathf.Sin(SunPath * Mathf.PI) * GameRules.Day.FullSun);
        }
    }

    // 0 = sunrise, 0.5 = noon, 1 = sunset. It goes back during the night.
    public float SunPath
    {
        get
        {
            if (!IsRunning) return 0.5f;
            return IsNight ? 1f - NightPath : time / DayPart;
        }
    }

    // From sunset to sunrise, 0 to 1
    public float NightPath => IsNight ? (time - DayPart) / (1f - DayPart) : 0f;

    // Where the sun is on its circle, in degrees: 0 = noon, 90 = sunset, 180 = midnight
    public float SunAngle => IsNight ? 90f + NightPath * 180f : (SunPath - 0.5f) * 180f;

    // 1 = really night, in between it is dusk or dawn
    public float Darkness =>
        Mathf.SmoothStep(0f, 1f, Mathf.Min(NightPath, 1f - NightPath) / GameRules.Day.DuskPart);

    // Day and night both count as twelve hours, so the clock runs faster at night
    public float Hour
    {
        get
        {
            float sunrise = GameRules.Day.Sunrise;
            return IsNight ? Mathf.Repeat(sunrise + 12f + NightPath * 12f, 24f) : sunrise + SunPath * 12f;
        }
    }

    public void SetHour(float hour)
    {
        float halfDays = Mathf.Repeat(hour - GameRules.Day.Sunrise, 24f) / 12f;   // since sunrise, 1 = sunset
        time = halfDays < 1f ? halfDays * DayPart : DayPart + (halfDays - 1f) * (1f - DayPart);
    }

    public void Tick(float deltaTime)
    {
        if (IsRunning && !IsPaused) time = Mathf.Repeat(time + deltaTime / Length, 1f);
    }
}
