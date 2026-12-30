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
            pulse.Phase = Mathf.Repeat(pulse.Phase + speed * deltaTime, settings.Spacing);
        }
    }

    // For the shader: how far they are and how strong
    public Vector4 GetState(int index) => new(pulses[index].Phase, GetStrength(pulses[index].Flow));

    // Starting and stopping show right away
    private float BlendFlow(float shown, float real, float blend)
    {
        bool hasPulses = shown >= settings.LeastPower && real >= settings.LeastPower;
        return hasPulses ? Mathf.Lerp(shown, real, blend) : real;
    }

    // 0 to 1. From a hand crank to a power plant is a factor of thousands, so it counts the digits.
    private float GetStrength(float flow)
    {
        if (flow < settings.LeastPower) return 0f;
        return Mathf.Lerp(settings.LeastBrightness, 1f, Mathf.Log(1f + flow, 1f + settings.FullPower));
    }
}
