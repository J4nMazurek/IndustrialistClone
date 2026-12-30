using UnityEngine;

// The direction, colour and strength of the sun and the moon. Sits on the Directional Light, which is the sun by day
// and the moon by night. Daylight tells it what moment of the day it is.
// It sets the intensity and the colour of the Light itself, so change those here.
[RequireComponent(typeof(Light))]
public class SunAndMoon : MonoBehaviour
{
    private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
    private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");

    [Header("Sun")]
    [Tooltip("Where the sun is at noon, in degrees clockwise from the top of the top-down view.")]
    [SerializeField, Range(0f, 360f)] private float sunDirection = 300f;
    [Tooltip("Degrees above the horizon at noon. Lower gives longer shadows.")]
    [SerializeField, Range(5f, 90f)] private float sunHeight = 42f;
    [Tooltip("At noon without clouds.")]
    [SerializeField, Min(0f)] private float sunIntensity = 2.2f;
    [Tooltip("At noon.")]
    [SerializeField] private Color sunColor = new(1f, 0.945f, 0.86f);
    [Tooltip("At sunrise and sunset.")]
    [SerializeField] private Color lowSunColor = new(1f, 0.62f, 0.34f);

    [Header("Moon")]
    [Tooltip("Degrees above the horizon at midnight.")]
    [SerializeField, Range(20f, 90f)] private float moonHeight = 50f;
    [Tooltip("Degrees the moon moves in one night.")]
    [SerializeField, Range(0f, 180f)] private float moonPath = 60f;
    [SerializeField, Min(0f)] private float moonIntensity = 0.5f;
    [SerializeField] private Color moonColor = new(0.72f, 0.83f, 1f);

    [Header("Behind clouds")]
    [Tooltip("How fast clouds take away the light of the sun. 1 = half the sun is half the light, higher = less light.")]
    [SerializeField, Min(0.1f)] private float cloudsDimSun = 1.3f;
    [Tooltip("What is left of the moonlight behind thick clouds.")]
    [SerializeField, Range(0f, 1f)] private float moonBehindClouds = 0.3f;
    [Tooltip("How dark shadows still are behind thick clouds.")]
    [SerializeField, Range(0f, 1f)] private float shadowsBehindClouds = 0.6f;

    [Header("Shadows")]
    [Tooltip("How dark shadows are at night, compared to by day.")]
    [SerializeField, Range(0f, 1f)] private float nightShadows = 0.8f;
    [Tooltip("Degrees. The light never gets lower than this, so shadows don't get endless.")]
    [SerializeField, Range(1f, 45f)] private float lowestLight = 9f;
    [Tooltip("Degrees the light turns at a time. If it moved all the time, the edges of shadows would never stop shivering.")]
    [SerializeField, Range(0f, 5f)] private float turnStep = 0.2f;

    private Light shownLight;
    private float shadowStrength;   // as it is set on the light in the scene

    private void Awake()
    {
        shownLight = GetComponent<Light>();
        shownLight.useColorTemperature = false;
        shadowStrength = shownLight.shadowStrength;
        RenderSettings.sun = shownLight;
    }

    // The colour the sun gives everything, from white to the colour of sunset
    public Color GetTint(float lowSun) => Color.Lerp(Color.white, lowSunColor, lowSun);

    // Makes up for the light while the sun and the moon change over
    public Color GetMissingLight(float daylight)
    {
        float noonLight = sunIntensity * Mathf.Sin(sunHeight * Mathf.Deg2Rad);
        return sunColor * (noonLight * (1f - daylight) * 0.5f);
    }

    public void Show(DayClock clock, in SkyMoment moment)
    {
        Shader.SetGlobalVector(SunDirectionId, GetDirection(sunHeight, clock.SunAngle));
        Shader.SetGlobalVector(MoonDirectionId, GetDirection(moonHeight, GetMoonAngle(clock)));

        Vector3 direction = clock.IsNight ? GetMoonlight(clock) : GetSunlight(clock);
        transform.rotation = Quaternion.LookRotation(-direction);

        // The x-ray view darkens everything itself, so it always starts from the light of noon
        shownLight.intensity = Mathf.Lerp(GetIntensity(clock, moment), sunIntensity * moment.LightStrength, moment.XRay);
        shownLight.color = Color.Lerp(GetColor(clock, moment), sunColor, moment.XRay);

        float shadows = Mathf.Lerp(shadowsBehindClouds, 1f, moment.ClearSky * 1.5f) *
            Mathf.Lerp(1f, nightShadows, moment.Night);
        shownLight.shadowStrength = shadowStrength * Mathf.Lerp(shadows, 1f, moment.XRay);
    }

    // The light has faded out by the time it changes from one to the other
    private float GetIntensity(DayClock clock, in SkyMoment moment) => clock.IsNight
        ? moonIntensity * moment.Night * Mathf.Lerp(moonBehindClouds, 1f, moment.ClearSky)
        : sunIntensity * clock.Strength * Mathf.Pow(moment.ClearSky, cloudsDimSun);

    private Color GetColor(DayClock clock, in SkyMoment moment) =>
        clock.IsNight ? moonColor : Color.Lerp(sunColor, lowSunColor, moment.LowSun);

    // All directions point towards the sun or the moon

    private float GetMoonAngle(DayClock clock) => (clock.NightPath - 0.5f) * moonPath;

    private Vector3 GetMoonlight(DayClock clock) => GetDirection(moonHeight, RoundToStep(GetMoonAngle(clock)));

    // Like the sun itself, but never too low
    private Vector3 GetSunlight(DayClock clock)
    {
        Vector3 direction = GetDirection(sunHeight, RoundToStep(clock.SunAngle));
        float highest = Mathf.Sin(sunHeight * Mathf.Deg2Rad);
        float lowest = Mathf.Min(highest, Mathf.Sin(lowestLight * Mathf.Deg2Rad));
        float height = Mathf.Lerp(lowest, highest, direction.y / highest);
        Vector2 flat = new Vector2(direction.x, direction.z).normalized * Mathf.Sqrt(1f - height * height);
        return new Vector3(flat.x, height, flat.y);
    }

    private float RoundToStep(float angle) => turnStep > 0f ? Mathf.Round(angle / turnStep) * turnStep : angle;

    // A circle that is highest in the direction of the noon sun and goes under on both sides of it.
    // angle = 0 is the highest point.
    private Vector3 GetDirection(float height, float angle)
    {
        Vector3 highest = Quaternion.Euler(height, sunDirection + 180f, 0f) * Vector3.back;
        Vector3 side = Quaternion.Euler(0f, sunDirection + 90f, 0f) * Vector3.forward;
        return highest * Mathf.Cos(angle * Mathf.Deg2Rad) + side * Mathf.Sin(angle * Mathf.Deg2Rad);
    }
}
