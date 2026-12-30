using System.Collections.Generic;
using UnityEngine;

// A connection between two buildings. Power only goes one way through it.
// It can look like several wires side by side, its strands.
public class Wire
{
    // A wire never hangs lower than this part of the height of its lowest end
    private const float LowestPart = 0.5f;

    public int InstanceID { get; }
    public Build From { get; private set; }
    public Build To { get; private set; }
    public Voltage VoltageFrom { get; private set; }   // which of its wire points it hangs on
    public Voltage VoltageTo { get; private set; }
    public Voltage Voltage => (Voltage)Mathf.Max((int)VoltageFrom, (int)VoltageTo);   // for how thick it looks
    public float Flow { get; set; }    // kW, set by Electricity every step
    public float Length { get; }       // metres
    public IReadOnlyList<(Vector3 from, Vector3 to)> Strands { get; }

    public Wire(int instanceID, Build from, Build to, Voltage voltageFrom, Voltage voltageTo)
    {
        InstanceID = instanceID;
        From = from;
        To = to;
        VoltageFrom = voltageFrom;
        VoltageTo = voltageTo;
        Length = GetDistance(from.GetWireCenter(voltageFrom), to.GetWireCenter(voltageTo));
        Strands = GetStrands(from.GetWirePoints(voltageFrom), to.GetWirePoints(voltageTo));
    }

    // From the middle of the wire points at one end to that at the other
    public (Vector3 from, Vector3 to) Line => (From.GetWireCenter(VoltageFrom), To.GetWireCenter(VoltageTo));

    public Build GetOther(Build build) => build == From ? To : From;

    // Only for World, which has to tell the rest about it. The strands stay, they look the same both ways.
    public void TurnAround()
    {
        (From, To) = (To, From);
        (VoltageFrom, VoltageTo) = (VoltageTo, VoltageFrom);
        Flow = 0f;
    }

    // Height doesn't count, so a pole reaches equally far in every direction
    public static float GetDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // A point on a hanging wire, t goes from 0 to 1
    public static Vector3 GetPoint(Vector3 from, Vector3 to, float t)
    {
        float sag = Mathf.Min(Vector3.Distance(from, to) * GameRules.Power.WireSag, Mathf.Min(from.y, to.y) * LowestPart);
        return Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t));
    }

    public static Vector3 GetCenter(IReadOnlyList<Vector3> points)
    {
        if (points.Count == 0) return Vector3.zero;

        Vector3 sum = Vector3.zero;
        foreach (Vector3 point in points) sum += point;
        return sum / points.Count;
    }

    // The two ends of every strand between two buildings, one for each pair of wire points
    public static List<(Vector3 from, Vector3 to)> GetStrands(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b)
    {
        Vector3 direction = GetCenter(b) - GetCenter(a);
        List<Vector3> from = SortSideways(a, direction);
        List<Vector3> to = SortSideways(b, direction);

        int count = Mathf.Min(from.Count, to.Count);
        if (count == 1) return new() { GetClosest(from, to) };

        List<(Vector3 from, Vector3 to)> strands = new(count);
        for (int i = 0; i < count; i++) strands.Add((Pick(from, i, count), Pick(to, i, count)));
        return strands;
    }

    // From left to right seen along the line, so the strands don't cross
    private static List<Vector3> SortSideways(IReadOnlyList<Vector3> points, Vector3 direction)
    {
        const float SameSide = 0.05f;   // metres, points this close are above each other

        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
        List<Vector3> sorted = new(points);
        sorted.Sort((a, b) =>
        {
            float side = Vector3.Dot(a - b, right);
            return Mathf.Abs(side) > SameSide ? side.CompareTo(0f) : a.y.CompareTo(b.y);
        });
        return sorted;
    }

    // A single strand goes to the nearest point, so it doesn't run across the others
    private static (Vector3 from, Vector3 to) GetClosest(List<Vector3> from, List<Vector3> to)
    {
        const float Closer = 0.01f;   // so rounding errors don't decide between two points that are equally far

        (Vector3 from, Vector3 to) best = (from[0], to[0]);
        foreach (Vector3 a in from)
            foreach (Vector3 b in to)
                if ((a - b).sqrMagnitude < (best.from - best.to).sqrMagnitude - Closer) best = (a, b);
        return best;
    }

    // Spreads a few strands over more points: two over three use the outer ones
    private static Vector3 Pick(List<Vector3> points, int index, int count) =>
        points[Mathf.RoundToInt(index * (points.Count - 1f) / (count - 1f))];
}
