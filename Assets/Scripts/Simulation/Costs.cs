using System;
using System.Collections.Generic;
using UnityEngine;

// What building costs, and what deleting gives back. Prices are on the definitions, and those of wires in GameRules.
public static class Costs
{
    public static long OfWire(WireEnd from, WireEnd to) =>
        OfWire(from.Voltage, Wire.GetDistance(from.Position, to.Position));

    public static long OfWire(Voltage voltage, float length) =>
        Mathf.CeilToInt(length * (voltage == Voltage.High ? GameRules.Money.HighWirePrice : GameRules.Money.WirePrice));

    public static long OfWires(List<(WireEnd from, WireEnd to)> wires)
    {
        long cost = 0;
        foreach ((WireEnd from, WireEnd to) in wires) cost += OfWire(from, to);
        return cost;
    }

    // With what the player drew on it, for a circuit board or control panel
    public static long OfBuild(Build build) => build.Definition.Price + ((build.Task as DesignTask)?.Design.GetPrice() ?? 0);

    // What another drawing costs more, or gives back when it is less
    public static long OfChange(CircuitDesign old, CircuitDesign next)
    {
        long more = next.GetPrice() - old.GetPrice();
        return more >= 0 ? more : -GetRefund(-more);
    }

    public static long OfDataWire(Build from, Build to) => Mathf.CeilToInt(DataWire.GetLength(from, to) * GameRules.Money.DataWirePrice);

    // Only new pipes, and for a better one the difference
    public static long OfPipes(World world, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        long cost = 0;
        foreach ((Vector2Int cell, PlannedPipe planned) in plan)
            cost += planned.Definition.Price - (world.TryGetPipe(cell, out Pipe pipe) ? pipe.Definition.Price : 0);
        return Math.Max(0, cost);
    }

    public static long GetRefund(long price) => (long)(price * GameRules.Money.Refund);
    public static long GetRefund(Build build) => GetRefund(OfBuild(build));
    public static long GetRefund(Pipe pipe) => GetRefund(pipe.Definition.Price);
    public static long GetRefund(Wire wire) => GetRefund(OfWire(wire.Start, wire.End));
    public static long GetRefund(DataWire wire) => GetRefund(OfDataWire(wire.From.Build, wire.To.Build));

    // With the wires of the buildings, because those go too
    public static long GetRefund(WorldSelection selection)
    {
        long refund = 0;
        HashSet<Wire> wires = new(selection.Wires);
        HashSet<DataWire> dataWires = new();
        foreach (Build build in selection.Builds)
        {
            refund += GetRefund(build);
            wires.UnionWith(build.Wires);
            dataWires.UnionWith(build.DataWires);
        }
        foreach (Pipe pipe in selection.Pipes) refund += GetRefund(pipe);
        foreach (Wire wire in wires) refund += GetRefund(wire);
        foreach (DataWire wire in dataWires) refund += GetRefund(wire);
        return refund;
    }
}
