using System.Collections.Generic;

public enum DataProblem { None, NothingToRead, NothingToSet, AlreadyConnected }

// All data cables. In every step it first reads everything and then sets everything, so it doesn't matter in which order
// they were laid, and what goes through a gate comes out one step later. That also makes loops of gates work.
public class DataWires
{
    private class Input
    {
        public readonly List<DataWire> Wires = new();
        public float Next;
    }

    public Dictionary<int, DataWire> All { get; } = new();

    private readonly Dictionary<Signal, Input> inputs = new();

    public void Tick()
    {
        foreach (Input input in inputs.Values)
        {
            // With more than one cable on an input the highest counts, so for on and off that is an OR
            float highest = float.MinValue;
            foreach (DataWire wire in input.Wires)
            {
                float value = wire.Value;
                if (value > highest) highest = value;
            }
            input.Next = highest;
        }
        foreach ((Signal signal, Input input) in inputs) signal.Set(input.Next, SetBy.Logic);
    }

    public static DataProblem Check(DataEnd from, DataEnd to)
    {
        if (!from.TryGetSignal(out Signal source) || !CanRead(source)) return DataProblem.NothingToRead;
        if (!to.TryGetSignal(out Signal target) || !CanSet(target)) return DataProblem.NothingToSet;
        return Find(from, to) != null ? DataProblem.AlreadyConnected : DataProblem.None;
    }

    public static bool CanRead(Signal signal) => signal.Get != null && signal.Kind != SignalKind.Button && !signal.IsInput;
    public static bool CanSet(Signal signal) => signal.Change != null;

    public static DataWire Find(DataEnd from, DataEnd to)
    {
        foreach (DataWire wire in from.Build.DataWires)
            if (wire.From.Equals(from) && wire.To.Equals(to)) return wire;
        return null;
    }

    public void Add(DataWire wire)
    {
        All.Add(wire.InstanceID, wire);
        wire.From.Build.DataWires.Add(wire);
        if (wire.To.Build != wire.From.Build) wire.To.Build.DataWires.Add(wire);
        if (!inputs.TryGetValue(wire.Target, out Input input)) inputs.Add(wire.Target, input = new Input());
        input.Wires.Add(wire);
        wire.Target.IsWired = true;
    }

    public void Remove(DataWire wire)
    {
        All.Remove(wire.InstanceID);
        wire.From.Build.DataWires.Remove(wire);
        wire.To.Build.DataWires.Remove(wire);
        Input input = inputs[wire.Target];
        input.Wires.Remove(wire);
        if (input.Wires.Count > 0) return;
        inputs.Remove(wire.Target);
        wire.Target.IsWired = false;
        wire.Target.LoseLogic();
    }
}
