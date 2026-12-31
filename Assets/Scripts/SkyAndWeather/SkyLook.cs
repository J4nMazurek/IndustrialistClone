using System;
using UnityEngine;

// The colours of the sky and the light in the shade at one moment of the day
[Serializable]
public struct SkyLook
{
    [Tooltip("Also the colour of the fog.")]
    public Color Horizon;
    [Tooltip("Straight up.")]
    public Color Zenith;
    public Color Cloud;
    [Tooltip("The dark side of the clouds.")]
    public Color CloudShade;
    [Tooltip("Light in the shade that comes from above.")]
    [ColorUsage(false, true)] public Color SkyLight;
    [Tooltip("Light in the shade that comes from the sides.")]
    [ColorUsage(false, true)] public Color SideLight;
    [Tooltip("Light in the shade that comes back from the ground.")]
    [ColorUsage(false, true)] public Color GroundLight;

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

    // Smog hangs low, so it colours the horizon most. It is as bright as the sky is.
    public SkyLook InSmog(Color smog, float strength)
    {
        SkyLook look = this;
        look.Horizon = Tint(Horizon, strength);
        look.Zenith = Tint(Zenith, strength * 0.5f);
        look.Cloud = Tint(Cloud, strength * 0.7f);
        look.CloudShade = Tint(CloudShade, strength * 0.6f);
        look.SkyLight = Tint(SkyLight, strength * 0.3f);
        look.SideLight = Tint(SideLight, strength * 0.4f);
        return look;

        Color Tint(Color color, float amount) => Color.Lerp(color, smog * (color.grayscale / smog.grayscale), amount);
    }

    // The same moment under clouds: greyer and darker
    public SkyLook Behind(Color clouds, float greyness, float brightness)
    {
        // Clouds spread the light, so the shade doesn't lose as much as the sky
        float shade = Mathf.Sqrt(brightness) * Mathf.Lerp(1f, 1.25f, greyness);
        float cloud = brightness * Mathf.Lerp(1f, 0.8f, greyness);
        return new SkyLook
        {
            Horizon = Dull(Horizon, brightness),
            Zenith = Dull(Zenith, brightness),
            Cloud = Dull(Cloud, cloud),
            CloudShade = Dull(CloudShade, cloud),
            SkyLight = Dull(SkyLight, shade),
            SideLight = Dull(SideLight, shade),
            GroundLight = Dull(GroundLight, shade)
        };

        Color Dull(Color color, float strength) =>
            Color.Lerp(color, clouds * color.grayscale, greyness) * strength;
    }
}
