using System.Collections.Generic;
using UnityEngine;

// Why two buildings or nodes can't be connected
public enum WireProblem
{
    None, NoWirePoints, SameBuilding, WrongVoltage, AlreadyConnected, TooFar, BothGive, BothTake, OtherColor
}

// Which nodes a wire can go between
public static class WireRules
{
    private const float Tolerance = 0.01f;   // metres, for rounding errors

    // Whether power can go from one to the other at all
    public static bool CanSend(Build from, Build to) =>
        from.Definition.Power.CanGive && to.Definition.Power.CanTake;

    public static bool CanSend(PowerNode from, PowerNode to) => from.CanGive && to.CanTake;

    // Whether power goes from the last to the first. A generator only gives and a machine only takes, so with those it
    // doesn't matter where the player starts. isWanted = the player wants it backwards, which happens if it can.
    public static bool IsBackwards(Build first, Build last, bool isWanted = false) =>
        isWanted ? CanSend(last, first) : !CanSend(first, last) && CanSend(last, first);

    public static bool IsBackwards(PowerNode first, PowerNode last, bool isWanted = false) =>
        isWanted && CanSend(last, first) || !CanSend(first, last);

    public static bool CanConnect(Build a, Build b) =>
        Check(WirePick.AllOf(a), WirePick.AllOf(b)) == WireProblem.None;

    // Metres a wire between two buildings can be: whichever of the two reaches further
    public static float GetReach(PowerDefinition a, PowerDefinition b) => Mathf.Max(a.Reach, b.Reach);

    // ---- One wire ----

    public static WireProblem Check(WireEnd a, WireEnd b)
    {
        WireProblem problem = CheckBuildings(a.Build, b.Build);
        if (problem != WireProblem.None) return problem;
        if (a.Voltage != b.Voltage) return WireProblem.WrongVoltage;
        problem = CheckWays(a.Node, b.Node);
        if (problem != WireProblem.None) return problem;
        if (!Fits(a.Node.Color, b.Node.Color)) return WireProblem.OtherColor;
        if (FindWire(a.Node, b.Node) != null) return WireProblem.AlreadyConnected;
        return IsTooFar(a.Build, b.Build, a.Voltage) ? WireProblem.TooFar : WireProblem.None;
    }

    private static WireProblem CheckBuildings(Build a, Build b)
    {
        PowerDefinition powerA = a.Definition.Power, powerB = b.Definition.Power;
        if (powerA.Points.Length == 0 || powerB.Points.Length == 0) return WireProblem.NoWirePoints;
        if (a == b) return WireProblem.SameBuilding;
        if (!powerA.CanTake && !powerB.CanTake) return WireProblem.BothGive;
        if (!powerA.CanGive && !powerB.CanGive) return WireProblem.BothTake;
        return WireProblem.None;
    }

    private static WireProblem CheckWays(PowerNode a, PowerNode b)
    {
        if (CanSend(a, b) || CanSend(b, a)) return WireProblem.None;
        return a.CanTake ? WireProblem.BothTake : WireProblem.BothGive;
    }

    private static bool Fits(NodeColor a, NodeColor b) => a == b || a == NodeColor.None || b == NodeColor.None;

    public static Wire FindWire(PowerNode a, PowerNode b)
    {
        foreach (Wire wire in a.Wires)
            if (wire.GetOther(a) == b) return wire;
        return null;
    }

    // Counts from the middle of all nodes, so the colors of a pole reach equally far.
    // The tolerance also lets a wire of exactly the maximum length fit after its buildings are pasted or turned.
    private static bool IsTooFar(Build a, Build b, Voltage voltage) =>
        GetDistance(a, b, voltage) > GetReach(a.Definition.Power, b.Definition.Power) + Tolerance;

    private static float GetDistance(Build a, Build b, Voltage voltage) =>
        Wire.GetDistance(a.GetWireCenter(voltage), b.GetWireCenter(voltage));

    // Whether a wire from what is picked can go to this one
    public static bool CanReach(WirePick start, WireEnd end)
    {
        for (int point = 0; point < start.Build.Definition.Power.Points.Length; point++)
        {
            WireEnd from = new(start.Build, point);
            if (start.Includes(from) && Check(from, end) == WireProblem.None) return true;
        }
        return false;
    }

    // ---- What the player points at ----

    public static WireProblem Check(WirePick a, WirePick b) => Check(a, b, new(), new());

    // Finds the wires that would connect these two: one if a single node is picked, or else all colors that both have.
    // The ones that are there already go in existing. Clears both lists first. Also fills added if they are too far apart.
    public static WireProblem Check(WirePick a, WirePick b, List<(WireEnd a, WireEnd b)> added, List<Wire> existing)
    {
        added.Clear();
        existing.Clear();
        WireProblem problem = CheckBuildings(a.Build, b.Build);
        if (problem != WireProblem.None) return problem;
        a = PickNode(a, b, true);
        b = PickNode(b, a, false);
        if (!TryFindVoltage(a, b, out Voltage voltage)) return WireProblem.WrongVoltage;

        FindPairs(GetEnds(a, b, voltage), GetEnds(b, a, voltage), a.IsWhole && b.IsWhole, added);
        if (added.Count == 0) return WireProblem.OtherColor;
        problem = CheckWays(added[0].a.Node, added[0].b.Node);
        if (problem != WireProblem.None)
        {
            added.Clear();
            return problem;
        }

        for (int i = added.Count - 1; i >= 0; i--)
        {
            Wire wire = FindWire(added[i].a.Node, added[i].b.Node);
            if (wire == null) continue;
            existing.Add(wire);
            added.RemoveAt(i);
        }
        if (added.Count == 0) return WireProblem.AlreadyConnected;
        return IsTooFar(a.Build, b.Build, voltage) ? WireProblem.TooFar : WireProblem.None;
    }

    // A building with a way in and several ways out only gets one wire at a time: the way in if power goes to it, or
    // else the first way out that is still free. If they are connected already, it is about that wire.
    private static WirePick PickNode(WirePick pick, WirePick other, bool isStart)
    {
        PowerDefinition power = pick.Build.Definition.Power;
        if (!pick.IsAll || !power.HasWays) return pick;

        PowerDefinition otherPower = other.Build.Definition.Power;
        bool gives = otherPower.CanPassOn ? isStart : otherPower.CanTake;
        int best = -1;
        for (int point = 0; point < power.Points.Length; point++)
        {
            PowerNode node = new WireEnd(pick.Build, point).Node;
            if (node.CanGive != gives) continue;
            if (node.Wires.Exists(wire => wire.GetOther(node).Build == other.Build)) return WirePick.One(new WireEnd(pick.Build, point));
            if (best < 0 || (node.Wires.Count == 0 && new WireEnd(pick.Build, best).Node.Wires.Count > 0)) best = point;
        }
        return best < 0 ? pick : WirePick.One(new WireEnd(pick.Build, best));
    }

    // Two Substations fit in two ways. That takes the shortest, or the high voltage if they are equal.
    private static bool TryFindVoltage(WirePick a, WirePick b, out Voltage voltage)
    {
        bool hasHigh = HasEnd(a, Voltage.High) && HasEnd(b, Voltage.High);
        bool hasNormal = HasEnd(a, Voltage.Normal) && HasEnd(b, Voltage.Normal);
        bool isHighShorter = hasHigh && (!hasNormal ||
            GetDistance(a.Build, b.Build, Voltage.High) <= GetDistance(a.Build, b.Build, Voltage.Normal) + Tolerance);
        voltage = isHighShorter ? Voltage.High : Voltage.Normal;
        return hasHigh || hasNormal;
    }

    private static bool HasEnd(WirePick pick, Voltage voltage)
    {
        for (int point = 0; point < pick.Build.Definition.Power.Points.Length; point++)
        {
            WireEnd end = new(pick.Build, point);
            if (end.Voltage == voltage && pick.Includes(end)) return true;
        }
        return false;
    }

    // From left to right seen along the line, so wires of the same color don't cross
    private static List<WireEnd> GetEnds(WirePick pick, WirePick other, Voltage voltage)
    {
        List<WireEnd> ends = new();
        HashSet<PowerNode> found = new();   // a node can have two points, but only one wire goes to it
        for (int point = 0; point < pick.Build.Definition.Power.Points.Length; point++)
        {
            WireEnd end = new(pick.Build, point);
            if (end.Voltage == voltage && pick.Includes(end) && found.Add(end.Node)) ends.Add(end);
        }

        Vector3 along = other.Build.GetWireCenter(voltage) - pick.Build.GetWireCenter(voltage);
        Vector3 side = Vector3.Cross(Vector3.up, along);
        ends.Sort((a, b) => Vector3.Dot(a.Position, side).CompareTo(Vector3.Dot(b.Position, side)));
        return ends;
    }

    private static void FindPairs(List<WireEnd> a, List<WireEnd> b, bool wantsAll, List<(WireEnd a, WireEnd b)> pairs)
    {
        if (!wantsAll)
        {
            if (TryFindClosest(a, b, out (WireEnd a, WireEnd b) pair)) pairs.Add(pair);
            return;
        }
        // The other side is seen from the back, so there it goes the other way around
        b.Reverse();
        if (a[0].Node.Color == NodeColor.None || b[0].Node.Color == NodeColor.None) AddPairs(a, b, pairs);
        else
            foreach (NodeColor color in new[] { NodeColor.Red, NodeColor.Blue, NodeColor.White })
                AddPairs(a.FindAll(end => end.Node.Color == color), b.FindAll(end => end.Node.Color == color), pairs);
    }

    // If one side has fewer nodes, each of those gets several wires, so no node of the other side is left out
    private static void AddPairs(List<WireEnd> a, List<WireEnd> b, List<(WireEnd a, WireEnd b)> pairs)
    {
        if (a.Count == 0 || b.Count == 0) return;
        for (int i = 0; i < Mathf.Max(a.Count, b.Count); i++) pairs.Add((a[i % a.Count], b[i % b.Count]));
    }

    private static bool TryFindClosest(List<WireEnd> a, List<WireEnd> b, out (WireEnd a, WireEnd b) closest)
    {
        closest = default;
        float shortest = float.MaxValue;
        foreach (WireEnd endA in a)
            foreach (WireEnd endB in b)
            {
                float length = (endA.Position - endB.Position).sqrMagnitude;
                if (!Fits(endA.Node.Color, endB.Node.Color) || length >= shortest - Tolerance) continue;
                shortest = length;
                closest = (endA, endB);
            }
        return shortest < float.MaxValue;
    }
}
