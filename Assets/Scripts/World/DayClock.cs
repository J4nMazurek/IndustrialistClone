using UnityEngine;

// The time of day. The sun is up for three quarters of it, so nights are short.
// Without a length it stands still at noon.
public class DayClock
{
    private const float DayPart = 0.75f;      // of the whole day, from sunrise to sunset
    private const float Sunrise = 6f;         // hours, and sunset is twelve later
    private const float StartHour = 8f;
    private const float FullFrom = 1.6f;      // higher = the sun is at full strength for a longer part of the day
    private const float DuskPart = 0.2f;      // of the night, how long it takes to get dark

    public float Length { get; set; }         // seconds for a day and a night, 0 = always noon

    private float time;                       // 0 to 1, starts at sunrise

    public DayClock() => SetHour(StartHour);

    public bool IsRunning => Length > 0f;
    public bool IsNight => IsRunning && time >= DayPart;

    // How much sunlight there is without clouds, 0 to 1. Solar panels and the light in the scene both follow it.
    public float Strength => !IsRunning ? 1f : IsNight ? 0f : Mathf.Min(1f, Mathf.Sin(SunPath * Mathf.PI) * FullFrom);

    // 0 = sunrise, 0.5 = noon, 1 = sunset. It goes back during the night.
    public float SunPath => !IsRunning ? 0.5f : IsNight ? 1f - NightPath : time / DayPart;

    // From sunset to sunrise, 0 to 1
    public float NightPath => IsNight ? (time - DayPart) / (1f - DayPart) : 0f;

    // Where the sun is on its circle, in degrees: 0 = noon, 90 = sunset, 180 = midnight
    public float SunAngle => IsNight ? 90f + NightPath * 180f : (SunPath - 0.5f) * 180f;

    // 1 = really night, in between it is dusk or dawn
    public float Darkness => Mathf.SmoothStep(0f, 1f, Mathf.Min(NightPath, 1f - NightPath) / DuskPart);

    // Day and night both count as twelve hours, so the clock runs faster at night
    public float Hour => IsNight ? Mathf.Repeat(Sunrise + 12f + NightPath * 12f, 24f) : Sunrise + SunPath * 12f;

    public void SetHour(float hour)
    {
        float since = Mathf.Repeat(hour - Sunrise, 24f) / 12f;
        time = since < 1f ? since * DayPart : DayPart + (since - 1f) * (1f - DayPart);
    }

    public void Tick(float deltaTime)
    {
        if (IsRunning) time = Mathf.Repeat(time + deltaTime / Length, 1f);
    }
}
