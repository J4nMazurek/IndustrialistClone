using UnityEngine;
using UnityEngine.Rendering;

// The colours of the sky, the light in the shade and the fog. Sits on "Daylight" in the Hierarchy.
// It starts from a sunny noon (the sky material and the light in the shade below) and changes that with the time
// of day and the weather. The sun and the moon are on the Directional Light, see SunAndMoon.
// Changes in Play mode show right away. Outside Play mode the scene keeps its own light settings.
[DefaultExecutionOrder(50)]   // after the camera has moved
public class Daylight : MonoBehaviour
{
    private const float LongestStep = 0.1f;   // seconds, so the clouds don't jump after a hitch

    private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
    private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
    private static readonly int CloudId = Shader.PropertyToID("_CloudColor");
    private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
    private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");
    private static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    private static readonly int CloudMoveId = Shader.PropertyToID("_CloudMove");
    private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
    private static readonly int GlowId = Shader.PropertyToID("_GlowStrength");
    private static readonly int NightId = Shader.PropertyToID("_SkyNight");
    private static readonly int WindDirectionId = Shader.PropertyToID("_WindDirection");

    [SerializeField] private WorldController worldController;
    [SerializeField] private SunAndMoon sunAndMoon;
    [Tooltip("Makes it dark in rooms.")]
    [SerializeField] private Indoors indoors;
    [Tooltip("The sky at noon on a sunny day. Its horizon colour is also the colour of the fog.")]
    [SerializeField] private Material noonSky;

    [Header("Light in the shade at noon")]
    [Tooltip("From above.")]
    [SerializeField, ColorUsage(false, true)] private Color skyLight = new(0.6f, 0.66f, 0.75f);
    [Tooltip("From the sides.")]
    [SerializeField, ColorUsage(false, true)] private Color sideLight = new(0.58f, 0.6f, 0.63f);
    [Tooltip("Back from the ground.")]
    [SerializeField, ColorUsage(false, true)] private Color groundLight = new(0.36f, 0.34f, 0.32f);

    [Header("Fog, in metres")]
    [Tooltip("The fog starts this far from the camera, and further when the camera is high up.")]
    [SerializeField, Min(0f)] private float fogStart = 20f;
    [Tooltip("From here on there is only fog.")]
    [SerializeField, Min(1f)] private float fogEnd = 400f;
    [Tooltip("How far you can see in a storm, compared to normal.")]
    [SerializeField, Range(0.1f, 1f)] private float stormSight = 0.5f;

    [Header("Smog, from pollution")]
    [Tooltip("%. It starts at the first one and is at its worst at the second.")]
    [SerializeField] private Vector2 smogBetween = new(15f, 120f);
    [SerializeField] private Color smog = new(0.6f, 0.52f, 0.38f);
    [Tooltip("How far you can see in the worst smog, compared to normal.")]
    [SerializeField, Range(0.05f, 1f)] private float smogSight = 0.3f;
    [Tooltip("How much of the sky takes the colour of the smog at its worst.")]
    [SerializeField, Range(0f, 1f)] private float smogStrength = 0.75f;

    [Header("Time of day")]
    [Tooltip("Below this part of its height at noon, the light of the sun turns warm.")]
    [SerializeField, Range(0.05f, 1f)] private float lowSunFrom = 0.5f;
    [Tooltip("The sky at sunrise and sunset.")]
    [SerializeField] private SkyLook lowSun = new()
    {
        Horizon = new(0.78f, 0.6f, 0.5f), Zenith = new(0.2f, 0.27f, 0.44f),
        Cloud = new(0.95f, 0.68f, 0.52f), CloudShade = new(0.42f, 0.38f, 0.46f),
        SkyLight = new(0.58f, 0.57f, 0.65f), SideLight = new(0.57f, 0.53f, 0.55f), GroundLight = new(0.34f, 0.31f, 0.3f)
    };
    [SerializeField] private SkyLook night = new()
    {
        Horizon = new(0.19f, 0.225f, 0.29f), Zenith = new(0.04f, 0.06f, 0.12f),
        Cloud = new(0.26f, 0.3f, 0.39f), CloudShade = new(0.12f, 0.145f, 0.2f),
        SkyLight = new(0.33f, 0.37f, 0.46f), SideLight = new(0.32f, 0.35f, 0.42f), GroundLight = new(0.2f, 0.21f, 0.24f)
    };

    [Header("Clouds")]
    [Tooltip("Everything turns towards this colour under thick clouds.")]
    [SerializeField] private Color overcast = new(0.97f, 1f, 1.05f);
    [Tooltip("How bright the sky still is without any sun coming through.")]
    [SerializeField, Range(0f, 1f)] private float stormBrightness = 0.5f;
    [Tooltip("Cloud Cover on the sky material without any sun coming through. Far past 1 there isn't a hole left in the clouds.")]
    [SerializeField, Min(0f)] private float stormCloudCover = 1.5f;
    [Tooltip("How fast the clouds move without wind and in a storm, compared to the speed on the sky material.")]
    [SerializeField] private Vector2 cloudSpeed = new(0.2f, 2.4f);

    // These go by how much sun the clouds let through, which is Sun in the weather of the game rules.
    // 1 = a clear sky, 0 = nothing. X is where it starts and Y where it is at its strongest.
    [Header("What clouds do, by the Sun they let through")]
    [Tooltip("The sky turns grey between these two.")]
    [SerializeField] private Vector2 greySky = new(0.85f, 0.2f);
    [Tooltip("With less than this the sky gets darker too.")]
    [SerializeField, Range(0.01f, 1f)] private float darkerBelow = 0.7f;
    [Tooltip("The disc of the sun disappears between these two.")]
    [SerializeField] private Vector2 hiddenSun = new(0.75f, 0.3f);
    [Tooltip("The fog comes closer between these two.")]
    [SerializeField] private Vector2 closeFog = new(0.5f, 0.1f);
    [Tooltip("What is left of the glow around the sun behind thick clouds.")]
    [SerializeField, Range(0f, 1f)] private float glowBehindClouds = 0.1f;

    [Header("The sun at sunrise and sunset, compared to noon")]
    [Tooltip("How blinding its disc is.")]
    [SerializeField, Min(0f)] private float lowSunDisc = 0.35f;
    [Tooltip("How strong the glow around it is.")]
    [SerializeField, Min(0f)] private float lowSunGlow = 1.4f;

    // Light from the sides right now. The rain has this colour.
    public Color SideLight { get; private set; }

    private Weather Weather => worldController.World.Weather;
    private float Smog => Mathf.InverseLerp(smogBetween.x, smogBetween.y, worldController.World.Air.Pollution);

    private Material sky;              // a copy, so the asset stays as it is
    private float noonReflections;     // how strong reflections are in the scene
    private float cloudMove;           // how far the wind has blown the clouds

    private void Start()
    {
        noonReflections = RenderSettings.reflectionIntensity;
        sky = new Material(noonSky);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        ShowMoment();
        DynamicGI.UpdateEnvironment();   // what shiny things reflect
    }

    private void OnDestroy()
    {
        Destroy(sky);
        Shader.SetGlobalFloat(NightId, 0f);   // the scene view uses the same shader
    }

    private void LateUpdate()
    {
        if (Application.isEditor) sky.CopyPropertiesFromMaterial(noonSky);   // so changes to the material show right away
        MoveClouds();
        ShowMoment();
        SetFogDistance();
    }

    private void MoveClouds()
    {
        float wind = Weather.Wind;
        float speed = noonSky.GetFloat(CloudSpeedId) * Mathf.Lerp(cloudSpeed.x, cloudSpeed.y, wind * wind);
        cloudMove += Mathf.Min(Time.deltaTime, LongestStep) * speed;
        Shader.SetGlobalFloat(CloudMoveId, cloudMove);
        Shader.SetGlobalVector(WindDirectionId, GameRules.Weather.WindDirection.normalized);
    }

    private void ShowMoment()
    {
        SkyMoment moment = new(Weather, lowSunFrom, XRayView.Strength);
        SkyLook noon = GetNoon();
        SkyLook look = GetLook(noon, moment).InSmog(smog, Smog * smogStrength);

        SetSky(look, moment);
        SetShade(noon, look, moment);
        sunAndMoon.Show(Weather.Clock, moment);
        SideLight = look.SideLight;
    }

    // What is set on the material and on this component
    private SkyLook GetNoon() => new()
    {
        Horizon = noonSky.GetColor(HorizonId),
        Zenith = noonSky.GetColor(ZenithId),
        Cloud = noonSky.GetColor(CloudId),
        CloudShade = noonSky.GetColor(CloudShadeId),
        SkyLight = skyLight,
        SideLight = sideLight,
        GroundLight = groundLight
    };

    // From noon to dusk to night, and all of that behind clouds
    private SkyLook GetLook(in SkyLook noon, in SkyMoment moment)
    {
        float greyness = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(greySky.x, greySky.y, moment.ClearSky));
        greyness *= 1f - moment.Night * 0.5f;   // a cloudy night is still a little blue
        float brightness = Mathf.Lerp(stormBrightness, 1f, moment.ClearSky / darkerBelow);
        brightness = Mathf.Lerp(brightness, 1f, moment.Night * 0.6f);   // it is dark enough then

        SkyLook dusk = SkyLook.Lerp(noon, lowSun, moment.LowSun);
        return SkyLook.Lerp(dusk, night, moment.Night).Behind(overcast, greyness, brightness);
    }

    private void SetSky(in SkyLook look, in SkyMoment moment)
    {
        sky.SetColor(HorizonId, look.Horizon);
        sky.SetColor(ZenithId, look.Zenith);
        sky.SetColor(CloudId, look.Cloud);
        sky.SetColor(CloudShadeId, look.CloudShade);
        RenderSettings.fogColor = look.Horizon;
        Shader.SetGlobalFloat(NightId, moment.Night);

        sky.SetFloat(CloudCoverId, Mathf.LerpUnclamped(stormCloudCover, noonSky.GetFloat(CloudCoverId), moment.ClearSky));

        // The disc of the sun is gone behind thick clouds, and not as blinding when it's low
        float disc = Mathf.InverseLerp(hiddenSun.y, hiddenSun.x, moment.ClearSky) * Mathf.Lerp(1f, lowSunDisc, moment.LowSun);
        Color discColor = noonSky.GetColor(SunColorId) * sunAndMoon.GetTint(moment.LowSun);
        sky.SetColor(SunColorId, discColor * Mathf.Max(disc, 0.001f));

        float glow = Mathf.Lerp(glowBehindClouds, 1f, moment.ClearSky) * Mathf.Lerp(1f, lowSunGlow, moment.LowSun);
        sky.SetFloat(GlowId, noonSky.GetFloat(GlowId) * glow);
    }

    // The x-ray view darkens everything itself, so there it is always the light of noon
    private void SetShade(in SkyLook noon, in SkyLook look, in SkyMoment moment)
    {
        Color extra = sunAndMoon.GetMissingLight(moment.LightStrength);
        float room = indoors.SkyLight;
        RenderSettings.ambientSkyColor = Color.Lerp(look.SkyLight, noon.SkyLight + extra, moment.XRay) * room;
        RenderSettings.ambientEquatorColor = Color.Lerp(look.SideLight, noon.SideLight + extra, moment.XRay) * room;
        RenderSettings.ambientGroundColor = Color.Lerp(look.GroundLight, noon.GroundLight + extra, moment.XRay) * room;

        // Shiny things keep the reflection of the first sky, so it only gets darker
        float brightness = Mathf.Lerp(look.SkyLight.grayscale / noon.SkyLight.grayscale, 1f, moment.XRay);
        RenderSettings.reflectionIntensity = noonReflections * Mathf.Clamp01(brightness) * indoors.Reflections;
    }

    // The top-down camera is far up, and the ground right below it shouldn't be in the fog
    private void SetFogDistance()
    {
        Camera view = Camera.main;
        float height = view != null ? Mathf.Max(0f, view.transform.position.y) : 0f;
        float sight = Mathf.Lerp(1f, stormSight, Mathf.InverseLerp(closeFog.x, closeFog.y, Weather.ClearSky));
        sight *= Mathf.Lerp(1f, smogSight, Smog);
        RenderSettings.fogStartDistance = fogStart * sight + height;
        RenderSettings.fogEndDistance = fogEnd * sight + height;
    }
}
