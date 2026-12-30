using UnityEngine;

// What the time of day and the weather are like right now, in the numbers that the sky and the light need.
// All of them go from 0 to 1.
public readonly struct SkyMoment
{
    public readonly float ClearSky;        // what the clouds let through, 1 = a clear sky
    public readonly float LowSun;          // 1 = the sun is at the horizon. Stays 1 all night, so the night starts from the colours of dusk.
    public readonly float Night;           // 1 = dark
    public readonly float LightStrength;   // how much light the sun or the moon gives. It is 0 when one takes over from the other.
    public readonly float XRay;            // how far the x-ray view is faded in

    // lowSunFrom: below this part of its height the sun counts as low
    public SkyMoment(Weather weather, float lowSunFrom, float xRay)
    {
        DayClock clock = weather.Clock;
        float sunHeight = Mathf.Cos(clock.SunAngle * Mathf.Deg2Rad);
        ClearSky = weather.ClearSky;
        LowSun = 1f - Mathf.SmoothStep(0f, 1f, sunHeight / lowSunFrom);
        Night = clock.Darkness;
        LightStrength = Mathf.Max(clock.Strength, clock.Darkness);
        XRay = xRay;
    }
}
