using System.Collections.Generic;
using UnityEngine;

// Makes a CircuitDesign work. Chips are taken apart, so in the end it is one flat list of gates that hand numbers to each
// other. Only the gates whose inputs changed do something, so a big board that stands still costs nothing.
// A signal goes one gate further in every round, and a step of the world has many rounds: how many is up to the board.
public class CircuitRunner
{
    public const int MostGates = 30000;    // with everything in all of its chips
    private const int MostWork = 60000;    // gates in one step of the world. With more it goes on in the next, so no loop can stop the game
    public const int MostNesting = 24;     // chips in chips

    // A design in here, with the places of its gates and what is in its chips
    public class Instance
    {
        public readonly Dictionary<int, int> Gates = new();        // by the ID of the part
        public readonly Dictionary<int, Instance> Chips = new();
    }

    private class Node
    {
        public Gate Gate;
        public List<(int node, int pin)>[] Targets;   // for each output
        public List<(int node, int output)>[] Sources;   // for each input
        public float[] Told;                          // the outputs that its targets know about
        public bool IsWaiting;                        // it is in the list for the next round
    }

    public Instance Root { get; }
    public int Count => nodes.Count;
    public bool IsTooBig { get; private set; }
    public bool HasSettled { get; private set; } = true;   // false = it was still changing after the last round

    private readonly List<Node> nodes = new();
    private readonly List<int> timed = new();     // gates that change by themselves
    private List<int> next = new(), current = new();

    public CircuitRunner(CircuitDesign design)
    {
        Root = Add(design, 0);
        for (int i = 0; i < nodes.Count; i++) Wake(i);
    }

    private Instance Add(CircuitDesign design, int depth)
    {
        Instance instance = new();
        if (depth > MostNesting)
        {
            IsTooBig = true;
            return instance;
        }
        foreach (CircuitPart part in design.Parts)
        {
            if (IsTooBig) return instance;
            if (part.IsChip)
            {
                if (design.Chips.TryGetValue(part.Chip, out CircuitDesign chip)) instance.Chips.Add(part.Id, Add(chip, depth + 1));
            }
            else if (GateTypes.TryFind(part.Type, out GateType type)) instance.Gates.Add(part.Id, Add(type, part));
        }
        foreach (CircuitWire wire in design.Wires)
        {
            if (!TryFind(instance, wire.From, wire.FromPin, false, out int from, out int output)) continue;
            if (!TryFind(instance, wire.To, wire.ToPin, true, out int to, out int input)) continue;
            nodes[from].Targets[output].Add((to, input));
            nodes[to].Sources[input].Add((from, output));
            nodes[to].Gate.IsUsed[input] = true;
        }
        return instance;
    }

    private int Add(GateType type, CircuitPart part)
    {
        Gate gate = new(type, part.Settings) { Text = part.Text };
        Node node = new() { Gate = gate, Told = new float[gate.Out.Length], Targets = CreateLists(gate.Out.Length), Sources = CreateLists(gate.In.Length) };
        if (type.IsTimed) timed.Add(nodes.Count);
        nodes.Add(node);
        if (nodes.Count > MostGates) IsTooBig = true;
        return nodes.Count - 1;

        static List<(int, int)>[] CreateLists(int count)
        {
            List<(int, int)>[] lists = new List<(int, int)>[count];
            for (int i = 0; i < count; i++) lists[i] = new List<(int, int)>();
            return lists;
        }
    }

    // A pin of a chip is the connection in it with that number
    private bool TryFind(Instance instance, int part, string pin, bool isInput, out int node, out int index)
    {
        index = 0;
        if (instance.Chips.TryGetValue(part, out Instance chip))
        {
            node = 0;
            return int.TryParse(pin, out int inside) && chip.Gates.TryGetValue(inside, out node) &&
                nodes[node].Gate.Type.Key == (isInput ? GateTypes.BoardInput : GateTypes.BoardOutput);
        }
        if (!instance.Gates.TryGetValue(part, out node)) return false;
        GateType type = nodes[node].Gate.Type;
        index = System.Array.IndexOf(isInput ? type.Inputs : type.Outputs, pin);
        return index >= 0 && index < (isInput ? nodes[node].Sources : nodes[node].Targets).Length;
    }

    // ---- Running ----

    public Gate GetGate(int node) => nodes[node].Gate;

    // After something else than another gate changed it, like the player or a data cable
    public void Wake(int node)
    {
        if (nodes[node].IsWaiting) return;
        nodes[node].IsWaiting = true;
        next.Add(node);
    }

    public void SetInput(int node, float value)
    {
        if (nodes[node].Gate.In[0] == value) return;
        nodes[node].Gate.In[0] = value;
        Wake(node);
    }

    public void Step(float deltaTime, int rounds)
    {
        foreach (int node in timed) Wake(node);
        // Time only passes in the first round. A gate that is woken again in a later one still has to know the time.
        for (int round = 0, work = 0; round < rounds && next.Count > 0 && work < MostWork; round++)
        {
            work += next.Count;
            RunRound(round == 0 ? deltaTime : 0f);
        }
        HasSettled = next.Count == 0;
    }

    // First all of them work, and only then their targets hear about it. So the order in the list doesn't matter.
    private void RunRound(float deltaTime)
    {
        (current, next) = (next, current);
        next.Clear();
        foreach (int index in current)
        {
            nodes[index].IsWaiting = false;
            nodes[index].Gate.Step(deltaTime);
        }
        foreach (int index in current)
        {
            Node node = nodes[index];
            for (int output = 0; output < node.Told.Length; output++)
            {
                float value = node.Gate.Out[output];
                if (node.Told[output] == value) continue;
                node.Told[output] = value;
                foreach ((int target, int pin) in node.Targets[output]) Tell(target, pin);
            }
        }
    }

    // The highest of all wires on that pin, the same as with data cables
    private void Tell(int target, int pin)
    {
        Node node = nodes[target];
        float highest = GetHighest(node.Sources[pin]);
        if (node.Gate.In[pin] == highest) return;
        node.Gate.In[pin] = highest;
        Wake(target);
    }

    private float GetHighest(List<(int node, int output)> sources)
    {
        float highest = float.MinValue;
        foreach ((int source, int output) in sources) highest = Mathf.Max(highest, nodes[source].Told[output]);
        return highest;
    }

    // ---- What it remembers ----

    // For a save. In the order of the gates, which only depends on the design.
    public void WriteState(List<float> state)
    {
        state.Clear();
        foreach (Node node in nodes)
        {
            state.AddRange(node.Gate.In);
            state.AddRange(node.Gate.Out);
            state.AddRange(node.Told);
            state.AddRange(node.Gate.Memory);
            state.Add(node.Gate.Waiting.Count);
            state.AddRange(node.Gate.Waiting);
        }
    }

    // Stops where it no longer fits, like after a change of a kind of gate in a newer version
    public void ReadState(List<float> state)
    {
        int place = 0;
        foreach (Node node in nodes)
        {
            Gate gate = node.Gate;
            if (!Fill(gate.In) || !Fill(gate.Out) || !Fill(node.Told) || !Fill(gate.Memory) || place >= state.Count) return;
            int waiting = (int)state[place++];
            if (waiting < 0 || place + waiting > state.Count) return;
            gate.Waiting.Clear();
            gate.Waiting.AddRange(state.GetRange(place, waiting));
            place += waiting;
        }

        bool Fill(float[] values)
        {
            if (place + values.Length > state.Count) return false;
            state.CopyTo(place, values, 0, values.Length);
            place += values.Length;
            return true;
        }
    }

    // After a change to the design: the gates that are still there go on with what they had
    public void TakeOver(CircuitRunner old)
    {
        TakeOver(Root, old, old.Root);
        // The wires carry it at once. Starting them at 0 would look like a change, and a counter would count it.
        foreach (Node node in nodes) node.Gate.Out.CopyTo(node.Told, 0);
        foreach (Node node in nodes)
            for (int pin = 0; pin < node.Sources.Length; pin++)
                if (node.Sources[pin].Count > 0) node.Gate.In[pin] = GetHighest(node.Sources[pin]);
    }

    private void TakeOver(Instance own, CircuitRunner old, Instance other)
    {
        foreach ((int part, int index) in own.Gates)
        {
            if (!other.Gates.TryGetValue(part, out int oldIndex)) continue;
            Gate gate = nodes[index].Gate, before = old.nodes[oldIndex].Gate;
            if (gate.Type != before.Type) continue;
            before.Memory.CopyTo(gate.Memory, 0);
            before.Out.CopyTo(gate.Out, 0);
            gate.Waiting.AddRange(before.Waiting);
            if (gate.Type.Key == GateTypes.BoardInput) gate.In[0] = before.In[0];
        }
        foreach ((int part, Instance chip) in own.Chips)
            if (other.Chips.TryGetValue(part, out Instance oldChip)) TakeOver(chip, old, oldChip);
    }
}
