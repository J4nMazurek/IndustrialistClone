using System;
using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end
public enum Voltage { Low, Medium, High }
public enum PowerRole { None, User, Generator, Battery, Pole }
public enum PowerSource { Recipe, Sun, Wind, Hand }   // what a generator needs to run

// Where a wire can be attached
[Serializable]
public struct WirePoint
{
    public Vector3 Position;   // from the middle of the unrotated building. Tools > Fill Build Menu sets it.
    public Voltage Voltage;
}

// What a building does with power. A pole only passes it on, and so do the Transformer and the Substation.
[Serializable]
public class PowerDefinition
{
    public const float DirectReach = 20f;   // metres, for buildings without a reach of their own
    public const float DirectPass = 200f;   // kW every building passes on, bigger machines as much as they use

    public PowerRole Role;
    [Tooltip("kW. What it uses, makes, or lets through. For a battery the most it takes or gives.")]
    public float Power;
    [Tooltip("What a generator runs on.")]
    public PowerSource Source;
    [Tooltip("kJ, only for batteries. 1000 kJ runs a 100 kW machine for 10 seconds.")]
    public float Stores;
    [Tooltip("How far a wire can go in metres. 0 = the normal 20.")]
    public float Reach;
    public WirePoint[] Points = Array.Empty<WirePoint>();

    public float Range => Reach > 0f ? Reach : DirectReach;   // how far a wire from here can go, in metres

    // kW from others that can go through it to the next building. What it uses, makes or stores itself is extra.
    public float PassesOn => Role == PowerRole.Pole ? Power : Mathf.Max(DirectPass, Power);

    // kJ it can hold. Generators hold two seconds of what they make, because steam comes in bursts.
    // Everything else only passes power on.
    public float Capacity => Role switch
    {
        PowerRole.Battery => Stores,
        PowerRole.Generator => Power * 2f,
        _ => 0f
    };

    // Low and medium voltage fit together. High voltage is a line of its own, only a Substation joins it to the rest.
    public static bool Fits(Voltage a, Voltage b) => (a == Voltage.High) == (b == Voltage.High);
    public bool HasHigh => Has(Voltage.High);
    public bool HasNormal => Has(Voltage.Low) || Has(Voltage.Medium);

    public bool Has(Voltage voltage) => CountPoints(voltage) > 0;

    private int CountPoints(Voltage voltage)
    {
        int count = 0;
        foreach (WirePoint point in Points)
            if (point.Voltage == voltage) count++;
        return count;
    }
}
