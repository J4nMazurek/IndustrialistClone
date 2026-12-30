using UnityEngine;

// Why two buildings can't be connected
public enum WireProblem { None, NoWirePoints, SameBuilding, WrongVoltage, AlreadyConnected, TooFar, BothGive, BothTake }

// Which buildings a wire can go between
public static class WireRules
{
    private const float Tolerance = 0.01f;   // metres, for rounding errors

    public static bool CanConnect(Build a, Build b) => Check(a, b, out _, out _) == WireProblem.None;

    // Whether power can go from one to the other at all
    public static bool CanSend(Build from, Build to) =>
        from.Definition.Power.CanGive && to.Definition.Power.CanTake;

    // Finds which wire points a wire between two buildings would hang on, or why there can't be one.
    // Of the ones that fit it takes the pair with the shortest wire.
    public static WireProblem Check(Build a, Build b, out Voltage atA, out Voltage atB)
    {
        atA = Voltage.Low;
        atB = Voltage.Low;
        PowerDefinition powerA = a.Definition.Power;
        PowerDefinition powerB = b.Definition.Power;

        if (powerA.Points.Length == 0 || powerB.Points.Length == 0) return WireProblem.NoWirePoints;
        if (a == b) return WireProblem.SameBuilding;
        foreach (Wire wire in a.Wires)
            if (wire.GetOther(a) == b) return WireProblem.AlreadyConnected;
        if (!powerA.CanTake && !powerB.CanTake) return WireProblem.BothGive;
        if (!powerA.CanGive && !powerB.CanGive) return WireProblem.BothTake;

        // The highest voltage first, so two Substations side by side use their high ends
        float shortest = float.MaxValue;
        for (Voltage endA = Voltage.High; endA >= Voltage.Low; endA--)
            for (Voltage endB = Voltage.High; endB >= Voltage.Low; endB--)
            {
                if (!PowerDefinition.Fits(endA, endB) || !powerA.Has(endA) || !powerB.Has(endB)) continue;
                float length = Wire.GetDistance(a.GetWireCenter(endA), b.GetWireCenter(endB));
                if (length >= shortest - Tolerance) continue;
                shortest = length;
                atA = endA;
                atB = endB;
            }

        if (shortest == float.MaxValue) return WireProblem.WrongVoltage;
        // The tolerance also lets a wire of exactly the maximum length fit after its buildings are pasted or turned
        return shortest > GetReach(powerA, powerB) + Tolerance ? WireProblem.TooFar : WireProblem.None;
    }

    // Metres a wire between two buildings can be: whichever of the two reaches further
    public static float GetReach(PowerDefinition a, PowerDefinition b) => Mathf.Max(a.Reach, b.Reach);
}
