using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// A control panel that the player put together. Everything on it is a gate without wires: its pins are signals of the
// panel, and the data cables do the rest. The parts on the model are called "Button_P5", with the number of the part.
public class PanelTask : DesignTask
{
    public PanelTaskDefinition Definition { get; }

    [NotSaved] private Dictionary<int, Gate> gates = new();
    [NotSaved] private Dictionary<int, ValueGraph> graphs = new();
    [NotSaved] private readonly Dictionary<int, float> waited = new();   // seconds since the last value of a graph
    [NotSaved] private readonly List<(Gate gate, int pin, string key)> inputs = new();
    [NotSaved] private readonly Dictionary<int, NumberEntry> entries = new();   // of every Number Input

    public PanelTask(Build build, PanelTaskDefinition definition) : base(build)
    {
        Definition = definition;
        Start();
    }

    public override string FileEnding => BlueprintFiles.PanelEnding;

    protected override CircuitDesign CreateEmpty() => new() { Plates = Definition.Plates };

    protected override void Run(CircuitDesign design, bool isNew)
    {
        Dictionary<int, Gate> old = gates;
        Dictionary<int, ValueGraph> oldGraphs = graphs;
        gates = new Dictionary<int, Gate>();
        graphs = new Dictionary<int, ValueGraph>();
        inputs.Clear();
        entries.Clear();
        foreach (CircuitPart part in design.Parts)
        {
            if (!GateTypes.TryFind(part.Type, out GateType type)) continue;
            Gate gate = new(type, part.Settings) { Text = part.Text };
            gates.Add(part.Id, gate);
            for (int i = 0; i < gate.In.Length; i++) inputs.Add((gate, i, GetKey(part.Id, true, type.Inputs[i])));
            if (type.Key == PanelTypes.Number) entries.Add(part.Id, new NumberEntry(gate));
            if (type.Key == PanelTypes.Graph) graphs.Add(part.Id, !isNew && oldGraphs.TryGetValue(part.Id, out ValueGraph graph) ? graph : new ValueGraph());
            if (isNew || !old.TryGetValue(part.Id, out Gate before) || before.Type != type) continue;
            before.Memory.CopyTo(gate.Memory, 0);
            before.In.CopyTo(gate.In, 0);
            before.Out.CopyTo(gate.Out, 0);
        }
    }

    public override void Tick(float deltaTime)
    {
        foreach ((Gate gate, int pin, string key) in inputs) gate.IsUsed[pin] = IsWired(key);
        foreach (Gate gate in gates.Values) gate.Step(deltaTime);
        foreach ((int part, ValueGraph graph) in graphs)
        {
            float time = waited.GetValueOrDefault(part) + deltaTime;
            bool isTime = time >= GetGraphStep(gates[part]);
            if (isTime) graph.Add(gates[part].In[0]);
            waited[part] = isTime ? 0f : time;
        }
    }

    private static float GetGraphStep(Gate graph) => graph.Settings[2] * 60f / ValueGraph.Length;

    public ControlScreen.Graph GetGraph(int part)
    {
        Gate gate = gates[part];
        return new ControlScreen.Graph { Values = graphs[part], Step = GetGraphStep(gate), Lowest = gate.Settings[0], Highest = gate.Settings[1] };
    }

    public NumberEntry GetEntry(int part) => entries[part];

    // The player typed it in the editor. Like a hand on the lever, so it isn't a step to undo.
    public void SetNumber(int part, float value)
    {
        if (!gates.TryGetValue(part, out Gate gate)) return;
        PanelTypes.SetNumber(gate, value);
        gate.Step(0f);
    }

    public override Gate FindGate(IReadOnlyList<int> path, int part) => gates.GetValueOrDefault(part);
    public override float GetValue(IReadOnlyList<int> path, int part, string pin) => 0f;   // there are no wires on it

    // ---- Signals ----

    private static string GetKey(int part, bool isInput, string pin) => $"{(isInput ? "In" : "Out")}_{part}_{pin}";

    // What it tells first, from top to bottom
    public override IEnumerable<Pin> GetPins(CircuitDesign design)
    {
        List<CircuitPart> parts = new(design.Parts);
        parts.Sort((a, b) => a.Position.y != b.Position.y ? b.Position.y.CompareTo(a.Position.y) : a.Position.x.CompareTo(b.Position.x));
        foreach (CircuitPart part in parts)
        {
            if (!GateTypes.TryFind(part.Type, out GateType type)) continue;
            for (int i = 0; i < type.Outputs.Length; i++) yield return new Pin { Part = part.Id, Index = i, Key = GetKey(part.Id, false, type.Outputs[i]) };
            for (int i = 0; i < type.Inputs.Length; i++) yield return new Pin { Part = part.Id, Index = i, IsInput = true, Key = GetKey(part.Id, true, type.Inputs[i]) };
        }
    }

    // "Pump 1", or "Pump 1: Light" when it has more than one pin
    protected override string GetName(Pin pin)
    {
        if (!gates.TryGetValue(pin.Part, out Gate gate)) return "";
        string name = GetTitle(pin.Part, gate), pinName = pin.IsInput ? gate.Type.Inputs[pin.Index] : gate.Type.Outputs[pin.Index];
        return gate.Type.Inputs.Length + gate.Type.Outputs.Length > 1 ? $"{name}: {pinName}" : name;
    }

    private static string GetTitle(int part, Gate gate) => gate.Text.Length > 0 && !gate.Type.HasLines ? gate.Text : $"{gate.Type.Name} {part}";

    // ---- What is on the model ----

    protected override void AddParts(ControlBoard board)
    {
        board.ClearParts();
        foreach ((int id, Gate gate) in gates)
        {
            string name = "P" + id;
            if (gate.Type.Key == "PanelButton")
                board.AddLamp("Glow_" + name, () => new ControlBoard.Lamp(gate.Out[0] > 0.5f || gate.IsInOn(0) ? PanelTypes.GetColor(gate) : LampColor.Off));
            if (gate.Type.Group == GateGroup.Control) board.Add(name, CreateControl(id, gate));
            else if (gate.Type.Part == PartKindName.Lamp)
                board.AddLamp(name, () => new ControlBoard.Lamp(gate.IsInOn(0) ? PanelTypes.GetColor(gate) : LampColor.Off, Gate.IsOn(gate.Settings[1])));
            else if (gate.Type.Part is PartKindName.Needle or PartKindName.Glow) board.AddReading(name, () => PanelTypes.GetPart(gate));
        }
    }

    private ControlBoard.Control CreateControl(int id, Gate gate)
    {
        Gate cover = FindCover(id);
        ControlBoard.Control control = new()
        {
            Label = GetTitle(id, gate), OnlyByHand = true, Get = () => gate.Memory[0], Set = value => gate.Memory[0] = value,
            GetText = () => gate.Out.Length == 0 ? "" : gate.Type.Part is PartKindName.Lever or PartKindName.Slider or PartKindName.Knob or PartKindName.Selector or PartKindName.Keypad
                ? gate.Out[0].ToString("0.###", CultureInfo.InvariantCulture) : gate.Out[0] > 0.5f ? "On" : "Off",
            IsHidden = cover != null ? () => cover.Memory[0] < 0.5f : null
        };
        switch (gate.Type.Key)
        {
            case "PanelButton":
                control.Get = () => 0f;
                control.Set = _ => { };
                control.Hold = _ => PanelTypes.Hold(gate);
                break;
            case "PanelEmergency": control.Set = _ => gate.Memory[0] = gate.Memory[0] > 0.5f ? 0f : 1f; break;
            case PanelTypes.Selector: control.Stops = (int)gate.Settings[0]; break;
            case PanelTypes.Number: control.Entry = entries[id]; break;
        }
        return control;
    }

    private Gate FindCover(int id)
    {
        CircuitPart part = Design.Find(id);
        if (part.Type == PanelTypes.Cover) return null;
        RectInt area = PartShape.Of(part, Design).GetArea(part.Position);
        CircuitPart cover = Design.Parts.Find(other => other.Type == PanelTypes.Cover && PartShape.Of(other, Design).GetArea(other.Position).Overlaps(area));
        return cover != null ? gates[cover.Id] : null;
    }

    // ---- Saving ----

    protected override void WriteState()
    {
        foreach (CircuitPart part in Design.Parts)
            if (gates.TryGetValue(part.Id, out Gate gate)) state.AddRange(gate.Memory);
    }

    protected override void ReadState()
    {
        int place = 0;
        foreach (CircuitPart part in Design.Parts)
        {
            if (!gates.TryGetValue(part.Id, out Gate gate)) continue;
            if (place + gate.Memory.Length > state.Count) return;
            state.CopyTo(place, gate.Memory, 0, gate.Memory.Length);
            place += gate.Memory.Length;
        }
    }
}
