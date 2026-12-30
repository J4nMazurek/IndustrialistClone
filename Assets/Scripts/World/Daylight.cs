using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Puts a DaylightDefinition on the sun, the sky and the fog, and changes it with the time of day and the weather.
// The scene keeps its own settings outside Play mode.
public class Daylight
{
    private const float LowSun = 0.5f;          // below this part of its height the light turns warm
    private const float LowestLight = 9f;       // degrees, so shadows don't get endless
    private const float LightStep = 0.2f;       // degrees the light turns at a time, about once a second
    private const float MoonPath = 60f;         // degrees the moon moves in one night
    private const float MostStep = 0.1f;        // seconds, so nothing jumps after a hitch

    private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
    private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
    private static readonly int CloudId = Shader.PropertyToID("_CloudColor");
    private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
    private static readonly int CloudCoverId = Shader.PropertyToID("_CloudCover");
    private static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
    private static readonly int GlowId = Shader.PropertyToID("_GlowStrength");
    private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");
    private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
    private static readonly int NightId = Shader.PropertyToID("_SkyNight");
    private static readonly int CloudMoveId = Shader.PropertyToID("_CloudMove");
    private static readonly int FlashId = Shader.PropertyToID("_SkyFlash");
    private static readonly int XRayId = Shader.PropertyToID("_XRayView");

    private readonly DaylightDefinition definition;
    private readonly Weather weather;
    private readonly Light sun;
    private readonly float shadowStrength = 1f;
    private readonly float reflections;
    private readonly Material sky;     // a copy, so the asset stays as it is
    private readonly Rain rain;
    private readonly Lightning lightning = new();

    private float cloudMove;
    private float xray;                // 0 to 1, how far the x-ray view is faded in

    public Daylight(DaylightDefinition definition, Weather weather)
    {
        this.definition = definition;
        this.weather = weather;
        foreach (Light light in Object.FindObjectsByType<Light>())
            if (light.type == LightType.Directional) sun = light;
        if (sun) shadowStrength = sun.shadowStrength;
        reflections = RenderSettings.reflectionIntensity;

        sky = new Material(definition.Sky);
        rain = new Rain(definition.Rain, definition.WetGround);
        weather.Clock.Length = definition.DayMinutes * 60f;

        RenderSettings.sun = sun;
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        Apply();
        DynamicGI.UpdateEnvironment();   // what shiny things reflect
    }

    public void Destroy()
    {
        rain.Destroy();
        Object.Destroy(sky);
        Shader.SetGlobalFloat(NightId, 0f);   // the scene view uses the same shader
        Shader.SetGlobalVector(FlashId, Vector4.zero);
    }

    // Call it after the camera has moved. The rain needs the models, to stay out from under them.
    public void Update(Camera camera, World world, IReadOnlyDictionary<int, GameObject> models)
    {
        float deltaTime = Mathf.Min(Time.deltaTime, MostStep);
#if UNITY_EDITOR
        weather.Clock.Length = definition.DayMinutes * 60f;
        sky.CopyPropertiesFromMaterial(definition.Sky);
#endif
        xray = Shader.GetGlobalFloat(XRayId);   // from BlueprintView
        cloudMove += deltaTime * definition.Sky.GetFloat(CloudSpeedId) * (0.2f + 2.2f * weather.Wind * weather.Wind);

        SkyLook look = Apply();

        // The top-down camera is far up, and there the ground right below it shouldn't be in the fog
        float height = Mathf.Max(0f, camera.transform.position.y);
        float sight = Mathf.Lerp(1f, definition.StormSight, Mathf.InverseLerp(0.5f, 0.1f, weather.Clear));
        RenderSettings.fogStartDistance = definition.FogStart * sight + height;
        RenderSettings.fogEndDistance = definition.FogEnd * sight + height;

        lightning.Update(deltaTime, weather.Rain);
        Shader.SetGlobalVector(FlashId, lightning.Shown);
        rain.Update(camera, weather, 1f - xray, look.SideLight, deltaTime, world, models);
    }

    private SkyLook Apply()
    {
        DayClock clock = weather.Clock;
        float clear = weather.Clear, night = clock.Darkness;
        // Stays 1 all night, so the colours of dusk are what the night starts from
        float low = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Cos(clock.SunAngle * Mathf.Deg2Rad) / LowSun);
        float grey = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 0.2f, clear));
        float bright = Mathf.Lerp(definition.StormBrightness, 1f, clear / 0.7f);
        bright = Mathf.Lerp(bright, 1f, night * 0.6f);   // it is dark enough then
        grey *= 1f - night * 0.5f;                       // and still a little blue

        SkyLook noon = GetNoon();
        SkyLook look = SkyLook.Lerp(SkyLook.Lerp(noon, definition.LowSun, low), definition.Night, night)
            .Behind(definition.Overcast, grey, bright);

        SetSky(look, clear, low, night);
        SetLight(noon, look, clear, low, night);
        return look;
    }

    // What is set in the asset, on a sunny day
    private SkyLook GetNoon() => new()
    {
        Horizon = definition.Sky.GetColor(HorizonId),
        Zenith = definition.Sky.GetColor(ZenithId),
        Cloud = definition.Sky.GetColor(CloudId),
        CloudShade = definition.Sky.GetColor(CloudShadeId),
        SkyLight = definition.SkyLight,
        SideLight = definition.SideLight,
        GroundLight = definition.GroundLight
    };

    private void SetSky(in SkyLook look, float clear, float low, float night)
    {
        sky.SetColor(HorizonId, look.Horizon);
        sky.SetColor(ZenithId, look.Zenith);
        sky.SetColor(CloudId, look.Cloud);
        sky.SetColor(CloudShadeId, look.CloudShade);
        // Far past 1 there isn't a hole left in the clouds
        sky.SetFloat(CloudCoverId, Mathf.LerpUnclamped(1.5f, definition.Sky.GetFloat(CloudCoverId), clear));
        // The disc is gone behind thick clouds, and not as blinding when it's low
        float disc = Mathf.InverseLerp(0.3f, 0.75f, clear) * Mathf.Lerp(1f, 0.35f, low);
        sky.SetColor(SunColorId, definition.Sky.GetColor(SunColorId) * Color.Lerp(Color.white, definition.LowSunColor, low) * Mathf.Max(disc, 0.001f));
        sky.SetFloat(GlowId, definition.Sky.GetFloat(GlowId) * Mathf.Lerp(0.1f, 1f, clear) * Mathf.Lerp(1f, 1.4f, low));

        DayClock clock = weather.Clock;
        Shader.SetGlobalVector(SunDirectionId, GetDirection(definition.SunHeight, clock.SunAngle));
        Shader.SetGlobalVector(MoonDirectionId, GetMoonDirection());
        Shader.SetGlobalFloat(NightId, night);
        Shader.SetGlobalFloat(CloudMoveId, cloudMove);
        RenderSettings.fogColor = look.Horizon;
    }

    // One light is the sun by day and the moon by night. It has faded out by the time it changes over.
    private void SetLight(in SkyLook noon, in SkyLook look, float clear, float low, float night)
    {
        DayClock clock = weather.Clock;
        float intensity = clock.IsNight
            ? definition.MoonIntensity * night * Mathf.Lerp(0.3f, 1f, clear)
            : definition.SunIntensity * clock.Strength * Mathf.Pow(clear, 1.3f);
        Color color = clock.IsNight ? definition.MoonColor : Color.Lerp(definition.SunColor, definition.LowSunColor, low);

        // The x-ray view darkens everything itself, so it always starts from the light of noon
        float share = Mathf.Max(clock.Strength, night);
        intensity = Mathf.Lerp(intensity, definition.SunIntensity * share, xray);
        color = Color.Lerp(color, definition.SunColor, xray);
        // Makes up for the light while that changes over
        Color extra = definition.SunColor * (definition.SunIntensity * Mathf.Sin(definition.SunHeight * Mathf.Deg2Rad) * (1f - share) * 0.5f);

        if (sun)
        {
            Vector3 direction = clock.IsNight ? GetMoonDirection(LightStep) : GetSunlight();
            sun.transform.rotation = Quaternion.LookRotation(-direction);
            sun.color = color;
            sun.intensity = intensity;
            float shadows = Mathf.Lerp(0.6f, 1f, clear * 1.5f) * Mathf.Lerp(1f, 0.8f, night);
            sun.shadowStrength = shadowStrength * Mathf.Lerp(shadows, 1f, xray);
            sun.useColorTemperature = false;
        }

        RenderSettings.ambientSkyColor = Color.Lerp(look.SkyLight, noon.SkyLight + extra, xray);
        RenderSettings.ambientEquatorColor = Color.Lerp(look.SideLight, noon.SideLight + extra, xray);
        RenderSettings.ambientGroundColor = Color.Lerp(look.GroundLight, noon.GroundLight + extra, xray);
        // Shiny things keep the reflection of the first sky, so it only gets darker
        RenderSettings.reflectionIntensity = reflections *
            Mathf.Clamp01(Mathf.Lerp(look.SkyLight.grayscale / noon.SkyLight.grayscale, 1f, xray));
    }

    // Light turns in small steps. If it moved all the time, the edges of shadows would never stop shivering.
    private static float Round(float angle, float step) => step > 0f ? Mathf.Round(angle / step) * step : angle;

    private Vector3 GetMoonDirection(float step = 0f) =>
        GetDirection(definition.MoonHeight, Round((weather.Clock.NightPath - 0.5f) * MoonPath, step));

    // Towards the sun, but never too low
    private Vector3 GetSunlight()
    {
        Vector3 direction = GetDirection(definition.SunHeight, Round(weather.Clock.SunAngle, LightStep));
        float highest = Mathf.Sin(definition.SunHeight * Mathf.Deg2Rad);
        float height = Mathf.Lerp(Mathf.Min(highest, Mathf.Sin(LowestLight * Mathf.Deg2Rad)), highest, direction.y / highest);
        Vector2 flat = new Vector2(direction.x, direction.z).normalized * Mathf.Sqrt(1f - height * height);
        return new Vector3(flat.x, height, flat.y);
    }

    // A circle that is highest in the direction of the noon sun and goes under on both sides of it
    private Vector3 GetDirection(float height, float angle)
    {
        Vector3 highest = Quaternion.Euler(height, definition.SunDirection + 180f, 0f) * Vector3.back;
        Vector3 side = Quaternion.Euler(0f, definition.SunDirection + 90f, 0f) * Vector3.forward;
        return highest * Mathf.Cos(angle * Mathf.Deg2Rad) + side * Mathf.Sin(angle * Mathf.Deg2Rad);
    }
}

// Now and then a soft light in the clouds, far away. Only the sky shows it, so it never flashes over the factory.
public class Lightning
{
    private const float LeastRain = 0.7f;
    private const float MinPause = 12f, MaxPause = 35f;   // seconds
    private const float RiseTime = 0.12f, FallTime = 0.35f;

    private float pause = MinPause;
    private float age = 100f;
    private Vector3 direction = Vector3.forward;

    // Direction, and in w how bright it is
    public Vector4 Shown { get; private set; }

    public void Update(float deltaTime, float rain)
    {
        pause -= deltaTime;
        age += deltaTime;
        if (pause <= 0f)
        {
            pause = Random.Range(MinPause, MaxPause);
            if (rain >= LeastRain)
            {
                age = 0f;
                direction = Quaternion.Euler(-Random.Range(6f, 16f), Random.Range(0f, 360f), 0f) * Vector3.forward;
            }
        }
        float strength = Mathf.Min(age / RiseTime, Mathf.Exp((RiseTime - age) / FallTime));
        Shown = new Vector4(direction.x, direction.y, direction.z, strength > 0.005f ? strength : 0f);
    }
}
