using System;
using UnityEngine;

// The colours of the sky and the light in the shade at one moment of the day
[Serializable]
public struct SkyLook
{
    public Color Horizon, Zenith, Cloud, CloudShade;
    [ColorUsage(false, true)] public Color SkyLight, SideLight, GroundLight;

    public static SkyLook Lerp(in SkyLook a, in SkyLook b, float t) => new()
    {
        Horizon = Color.Lerp(a.Horizon, b.Horizon, t),
        Zenith = Color.Lerp(a.Zenith, b.Zenith, t),
        Cloud = Color.Lerp(a.Cloud, b.Cloud, t),
        CloudShade = Color.Lerp(a.CloudShade, b.CloudShade, t),
        SkyLight = Color.Lerp(a.SkyLight, b.SkyLight, t),
        SideLight = Color.Lerp(a.SideLight, b.SideLight, t),
        GroundLight = Color.Lerp(a.GroundLight, b.GroundLight, t)
    };

    // The same moment under clouds: greyer and darker
    public SkyLook Behind(Color clouds, float grey, float brightness)
    {
        // Clouds spread the light, so the shade doesn't lose as much as the sky
        float shade = Mathf.Sqrt(brightness) * Mathf.Lerp(1f, 1.25f, grey);
        return new SkyLook
        {
            Horizon = Dull(Horizon, brightness),
            Zenith = Dull(Zenith, brightness),
            Cloud = Dull(Cloud, brightness * Mathf.Lerp(1f, 0.8f, grey)),
            CloudShade = Dull(CloudShade, brightness * Mathf.Lerp(1f, 0.8f, grey)),
            SkyLight = Dull(SkyLight, shade),
            SideLight = Dull(SideLight, shade),
            GroundLight = Dull(GroundLight, shade)
        };

        Color Dull(Color color, float strength) =>
            Color.Lerp(color, clouds * color.grayscale, grey) * strength;
    }
}

// How the sun, the sky, the fog and the rain look. Changes in Play mode show right away.
// The first part is a sunny noon. The time of day and the weather change it from there.
[CreateAssetMenu(fileName = "Daylight", menuName = "Definitions/Daylight")]
public class DaylightDefinition : ScriptableObject
{
    [field: Header("Sun")]
    [field: Tooltip("Where the sun is at noon, in degrees clockwise from the top of the top-down view.")]
    [field: SerializeField, Range(0f, 360f)] public float SunDirection { get; private set; } = 300f;
    [field: Tooltip("Degrees above the horizon at noon. Lower gives longer shadows.")]
    [field: SerializeField, Range(5f, 90f)] public float SunHeight { get; private set; } = 42f;
    [field: SerializeField] public Color SunColor { get; private set; } = new(1f, 0.945f, 0.86f);
    [field: SerializeField, Min(0f)] public float SunIntensity { get; private set; } = 2.2f;

    [field: Header("Light in the shade")]
    [field: SerializeField, ColorUsage(false, true)] public Color SkyLight { get; private set; } = new(0.6f, 0.66f, 0.75f);
    [field: SerializeField, ColorUsage(false, true)] public Color SideLight { get; private set; } = new(0.58f, 0.6f, 0.63f);
    [field: SerializeField, ColorUsage(false, true)] public Color GroundLight { get; private set; } = new(0.36f, 0.34f, 0.32f);

    [field: Header("Sky and fog")]
    [field: Tooltip("Its horizon colour is also the colour of the fog.")]
    [field: SerializeField] public Material Sky { get; private set; }
    [field: SerializeField, Min(0f)] public float FogStart { get; private set; } = 20f;     // metres
    [field: SerializeField, Min(1f)] public float FogEnd { get; private set; } = 400f;      // metres

    [field: Header("Time of day")]
    [field: Tooltip("Minutes for a day and a night. A quarter of it is night. 0 = always noon, and solar panels never stop.")]
    [field: SerializeField, Min(0f)] public float DayMinutes { get; private set; } = 20f;
    [field: Tooltip("The sun at sunrise and sunset.")]
    [field: SerializeField] public Color LowSunColor { get; private set; } = new(1f, 0.62f, 0.34f);
    [field: SerializeField] public SkyLook LowSun { get; private set; } = new()
    {
        Horizon = new(0.78f, 0.6f, 0.5f), Zenith = new(0.2f, 0.27f, 0.44f),
        Cloud = new(0.95f, 0.68f, 0.52f), CloudShade = new(0.42f, 0.38f, 0.46f),
        SkyLight = new(0.58f, 0.57f, 0.65f), SideLight = new(0.57f, 0.53f, 0.55f), GroundLight = new(0.34f, 0.31f, 0.3f)
    };
    [field: SerializeField] public Color MoonColor { get; private set; } = new(0.72f, 0.83f, 1f);
    [field: SerializeField, Min(0f)] public float MoonIntensity { get; private set; } = 0.5f;
    [field: Tooltip("Degrees above the horizon at midnight.")]
    [field: SerializeField, Range(20f, 90f)] public float MoonHeight { get; private set; } = 50f;
    [field: SerializeField] public SkyLook Night { get; private set; } = new()
    {
        Horizon = new(0.19f, 0.225f, 0.29f), Zenith = new(0.04f, 0.06f, 0.12f),
        Cloud = new(0.26f, 0.3f, 0.39f), CloudShade = new(0.12f, 0.145f, 0.2f),
        SkyLight = new(0.33f, 0.37f, 0.46f), SideLight = new(0.32f, 0.35f, 0.42f), GroundLight = new(0.2f, 0.21f, 0.24f)
    };

    [field: Header("Weather")]
    [field: Tooltip("Everything turns towards this colour under thick clouds.")]
    [field: SerializeField] public Color Overcast { get; private set; } = new(0.97f, 1f, 1.05f);
    [field: Tooltip("How bright the sky still is without any sun coming through.")]
    [field: SerializeField, Range(0f, 1f)] public float StormBrightness { get; private set; } = 0.5f;
    [field: Tooltip("How far you can see in a storm, compared to normal.")]
    [field: SerializeField, Range(0.1f, 1f)] public float StormSight { get; private set; } = 0.5f;
    [field: SerializeField] public Material Rain { get; private set; }
    [field: SerializeField] public Material WetGround { get; private set; }
}
