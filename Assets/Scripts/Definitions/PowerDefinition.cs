using System;
using UnityEngine;

// The numbers are saved in the definitions, so add new ones at the end
public enum Voltage { Low, Medium, High }
public enum PowerRole { None, Consumer, Generator, Battery, Pole }
public enum PowerSource { Recipe, Sun, Wind, Hand }   // what a generator needs to run

// Where a wire can be attached
[Serializable]
public struct WirePoint
{
    [Tooltip("Metres from the middle of the unturned building. Tools > Fill Build Menu sets it.")]
    public Vector3 Position;
    public Voltage Voltage;
}

// What a building does with power
[Serializable]
public class PowerDefinition
{
    [Tooltip("A pole only passes power on, and so do the Transformer and the Substation.")]
    public PowerRole Role;
    [Tooltip("kW. What it uses, makes, or lets through. For a battery the most it takes or gives.")]
    public float Kilowatts;
    public PowerSource Source;
    [Tooltip("kJ, only for batteries. 1000 kJ runs a 100 kW machine for 10 seconds.")]
    public float Stores;
    [Tooltip("How far a wire can go in metres. 0 = the Default Reach in the game rules.")]
    public float OwnReach;
    [Tooltip("Tools > Fill Build Menu finds them in the prefab. Only their voltage is set by hand.")]
    public WirePoint[] Points = Array.Empty<WirePoint>();

    // Metres a wire from here can go
    public float Reach => OwnReach > 0f ? OwnReach : GameRules.Power.DefaultReach;

    // Generators only give power and machines only take it. Poles and batteries do both.
    public bool CanGive => Role is PowerRole.Generator or PowerRole.Battery or PowerRole.Pole;
    public bool CanTake => Role != PowerRole.Generator;
    public bool CanPassOn => CanGive && CanTake;

    // kW from others that can go through it to the next building. What a battery stores or gives itself is extra.
    public float PassesOn => Role switch
    {
        PowerRole.Pole => Kilowatts,
        PowerRole.Battery => Kilowatts * GameRules.Power.BatteryPass,
        _ => 0f
    };

    // kJ it can hold. Everything except batteries and generators only passes power on.
    public float Capacity => Role switch
    {
        PowerRole.Battery => Stores,
        PowerRole.Generator => Kilowatts * GameRules.Power.GeneratorHolds,
        _ => 0f
    };

    public bool HasHigh => Has(Voltage.High);
    public bool HasNormal => Has(Voltage.Low) || Has(Voltage.Medium);

    public bool Has(Voltage voltage)
    {
        foreach (WirePoint point in Points)
            if (point.Voltage == voltage) return true;
        return false;
    }

    // Low and medium voltage fit together. High voltage is a line of its own, only a Substation joins it to the rest.
    public static bool Fits(Voltage a, Voltage b) => (a == Voltage.High) == (b == Voltage.High);
}
