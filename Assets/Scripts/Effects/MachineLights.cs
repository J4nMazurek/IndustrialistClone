using System.Collections.Generic;
using UnityEngine;

// The light of fires and lamps on machines that are working. Sits on "Lights", below "Machine effects",
// and a second one on "Floodlights", because those are beams that reach much further.
// There is a fixed number of lights, and the closest machines get them.
[DefaultExecutionOrder(51)]   // after MachineEffects has found the closest machines
public class MachineLights : MonoBehaviour
{
    // A light that machines borrow
    private class Lamp
    {
        public Light Light;
        public EffectSource Source;   // null = free
        public bool IsWanted;         // false = fading out, to make room for a closer one
        public float Strength;        // 0 to 1
    }

    [SerializeField] private Light lightTemplate;
    [Tooltip("The closest machines get them. More is slower. Counts from the next start.")]
    [SerializeField, Range(0, 100)] private int mostLights = 24;
    [Tooltip("Seconds to go on or off.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.6f;
    [Tooltip("Of all of them. The Intensity on the child Light does nothing.")]
    [SerializeField, Min(0f)] private float brightness = 0.22f;
    [Tooltip("What is left of them in bright sun, where a real fire hardly lights the ground.")]
    [SerializeField, Range(0f, 1f)] private float brightnessInSun = 0.3f;

    [Header("Fire")]
    [Tooltip("The most that is lost while it flickers.")]
    [SerializeField, Range(0f, 1f)] private float flicker = 0.3f;
    [SerializeField, Min(0f)] private float flickerSpeed = 7f;
    [Tooltip("A light with less blue than this counts as fire.")]
    [SerializeField, Range(0f, 1f)] private float fireBlue = 0.4f;

    private readonly List<Lamp> lamps = new();

    private void Awake()
    {
        lightTemplate.enabled = false;
        for (int i = 0; i < mostLights; i++) lamps.Add(new Lamp { Light = Instantiate(lightTemplate, transform) });
    }

    // The closest machines that are working get a light. One that is taken away fades out first.
    public void GiveTo(List<EffectSource> nearby)
    {
        nearby.Sort(static (a, b) => a.Distance.CompareTo(b.Distance));
        foreach (Lamp lamp in lamps) lamp.IsWanted = false;

        int left = lamps.Count;
        foreach (EffectSource source in nearby)
        {
            if (left == 0) break;
            if (!source.Animator.IsWorking) continue;   // one that flashes keeps its light while it is dark
            left--;
            Give(source);
        }
    }

    private void Give(EffectSource source)
    {
        Lamp lamp = Find(source) ?? Find(null);
        if (lamp == null) return;   // all others are still fading out, so it gets one the next time
        lamp.IsWanted = true;
        if (lamp.Source == source) return;

        lamp.Source = source;
        lamp.Light.color = source.Effect.Color;
        lamp.Light.range = source.Effect.Size;
        lamp.Light.transform.rotation = source.Facing * lightTemplate.transform.localRotation;
        lamp.Light.enabled = true;
    }

    public void Remove(EffectSource source)
    {
        Lamp lamp = Find(source);
        if (lamp != null) SwitchOff(lamp);
    }

    private Lamp Find(EffectSource source)
    {
        foreach (Lamp lamp in lamps)
            if (lamp.Source == source) return lamp;
        return null;
    }

    private void LateUpdate()
    {
        float dimming = RenderSettings.sun ? Mathf.Lerp(1f, brightnessInSun, RenderSettings.sun.intensity / 2f) : 1f;
        for (int i = 0; i < lamps.Count; i++)
            if (lamps[i].Source != null) UpdateLamp(lamps[i], i, dimming);
    }

    private void UpdateLamp(Lamp lamp, int number, float dimming)
    {
        EffectSource source = lamp.Source;
        bool isOn = lamp.IsWanted && source.IsEmitting;
        lamp.Strength = Mathf.MoveTowards(lamp.Strength, isOn ? 1f : 0f, Time.deltaTime / fadeTime);
        if (lamp.Strength <= 0f && !isOn)
        {
            SwitchOff(lamp);
            return;
        }

        if (source.HasOwnColor && isOn) lamp.Light.color = source.Color;   // or it would go dark before it is faded out
        float size = source.Effect.Size;
        lamp.Light.transform.position = source.Point.position;
        lamp.Light.intensity = lamp.Strength * GetFlicker(source, number) * dimming * size * size * brightness;
    }

    private float GetFlicker(EffectSource source, int number)
    {
        bool isFire = !source.HasOwnColor && source.Effect.Color.b < fireBlue;
        return isFire ? 1f - flicker * Mathf.PerlinNoise(Time.time * flickerSpeed, number * 13.7f) : 1f;
    }

    private static void SwitchOff(Lamp lamp)
    {
        lamp.Source = null;
        lamp.IsWanted = false;
        lamp.Strength = 0f;
        lamp.Light.enabled = false;
    }
}
