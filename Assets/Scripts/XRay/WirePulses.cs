using System.Collections.Generic;
using UnityEngine;

// The pulses that run through the wires in the x-ray view. More power makes them faster and brighter.
// This only keeps how far they are. XRayShader draws them.
public class WirePulses
{
    private class Pulse
    {
        public Wire Wire;
        public float Flow;    // kW like Wire.Flow, but small changes are evened out so it doesn't flicker
        public float Phase;   // metres it has moved, up to the space between two pulses
    }

    public int Count => pulses.Count;

    private readonly WirePulseSettings settings;
    private readonly List<Pulse> pulses = new();
    private readonly Dictionary<int, Pulse> pulsesByID = new();

    public WirePulses(WirePulseSettings settings) => this.settings = settings;

    public Wire GetWire(int index) => pulses[index].Wire;

    // After a change. Wires that were there before keep their pulses, so they don't jump.
    public void Match(World world)
    {
        pulses.Clear();
        foreach (Wire wire in world.Wires.Values)
        {
            if (!pulsesByID.TryGetValue(wire.InstanceID, out Pulse pulse))
                pulse = new Pulse { Wire = wire, Flow = wire.Flow };
            pulses.Add(pulse);
        }
        pulsesByID.Clear();
        foreach (Pulse pulse in pulses) pulsesByID.Add(pulse.Wire.InstanceID, pulse);
    }

    public void Update(float deltaTime)
    {
        float blend = 1f - Mathf.Exp(-settings.Smoothing * deltaTime);
        foreach (Pulse pulse in pulses)
        {
            pulse.Flow = BlendFlow(pulse.Flow, pulse.Wire.Flow, blend);
            float speed = Mathf.Lerp(settings.SlowestSpeed, settings.FastestSpeed, GetStrength(pulse.Flow));
            float distance = speed * Mathf.Sign(pulse.Flow) * deltaTime;
            pulse.Phase = Mathf.Repeat(pulse.Phase + distance, settings.Spacing);
        }
    }

    // For the shader: how far they are and how strong. A negative strength goes the other way.
    public Vector4 GetState(int index)
    {
        Pulse pulse = pulses[index];
        float direction = pulse.Flow < 0f ? -1f : 1f;
        return new Vector4(pulse.Phase, GetStrength(pulse.Flow) * direction);
    }

    // Starting, stopping and turning around show right away
    private float BlendFlow(float shown, float real, float blend)
    {
        bool hasPulses = Mathf.Abs(shown) >= settings.LeastPower && Mathf.Abs(real) >= settings.LeastPower;
        bool isSameWay = shown > 0f == real > 0f;
        return hasPulses && isSameWay ? Mathf.Lerp(shown, real, blend) : real;
    }

    // 0 to 1. From a hand crank to a power plant is a factor of thousands, so it counts the digits.
    private float GetStrength(float flow)
    {
        float power = Mathf.Abs(flow);
        if (power < settings.LeastPower) return 0f;
        return Mathf.Lerp(settings.LeastBrightness, 1f, Mathf.Log(1f + power, 1f + settings.FullPower));
    }
}
