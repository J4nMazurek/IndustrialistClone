using System;
using System.Collections.Generic;

// A circuit board: runs what the player drew on it. The inputs and outputs in the drawing are its signals.
public class BoardTask : DesignTask
{
    public BoardTaskDefinition Definition { get; }
    [field: NotSaved] public CircuitRunner Runner { get; private set; }

    public BoardTask(Build build, BoardTaskDefinition definition) : base(build)
    {
        Definition = definition;
        Start();
    }

    public override int MostGates => Definition.MostGates;
    public override string FileEnding => BlueprintFiles.BoardEnding;

    protected override CircuitDesign CreateEmpty() => new() { Size = Definition.Size };

    public override void Tick(float deltaTime) => Runner.Step(deltaTime, Definition.Rounds);

    protected override void Run(CircuitDesign design, bool isNew)
    {
        CircuitRunner old = Runner;
        Runner = new CircuitRunner(design);
        if (!isNew) Runner.TakeOver(old);
    }

    // The same drawing on a board of this size, and its counters and memories go on where they were
    public CircuitDesign Fit(CircuitDesign design)
    {
        CircuitDesign fitting = design.Clone();
        fitting.Size = Definition.Size;
        return fitting;
    }

    public void GoOnFrom(BoardTask other) => Runner.TakeOver(other.Runner);

    // ---- For the editor ----

    private CircuitRunner.Instance FindInstance(IReadOnlyList<int> path)
    {
        CircuitRunner.Instance instance = Runner.Root;
        foreach (int part in path)
            if (!instance.Chips.TryGetValue(part, out instance)) return null;
        return instance;
    }

    public override Gate FindGate(IReadOnlyList<int> path, int part) =>
        FindInstance(path) is { } instance && instance.Gates.TryGetValue(part, out int node) ? Runner.GetGate(node) : null;

    // Of a chip it is what the connection in it passes on
    public override float GetValue(IReadOnlyList<int> path, int part, string pin)
    {
        if (FindInstance(path) is not { } instance) return 0f;
        if (instance.Chips.TryGetValue(part, out CircuitRunner.Instance chip))
            return int.TryParse(pin, out int inside) && chip.Gates.TryGetValue(inside, out int pinNode) ? Runner.GetGate(pinNode).Out[0] : 0f;
        if (!instance.Gates.TryGetValue(part, out int node)) return 0f;
        Gate gate = Runner.GetGate(node);
        int index = Array.IndexOf(gate.Type.Outputs, pin);
        return index >= 0 ? gate.Out[index] : 0f;
    }

    public override void Press(IReadOnlyList<int> path, int part) => Work(path, part, gate =>
    {
        gate.Press();
        gate.IsHeld = GateTypes.IsButton(gate.Type);
    });

    public override void LetGo(IReadOnlyList<int> path, int part) => Work(path, part, gate => gate.IsHeld = false);

    private void Work(IReadOnlyList<int> path, int part, Action<Gate> change)
    {
        if (FindInstance(path) is not { } instance || !instance.Gates.TryGetValue(part, out int node)) return;
        change(Runner.GetGate(node));
        Runner.Wake(node);
    }

    // ---- Signals ----

    public override IEnumerable<Pin> GetPins(CircuitDesign design)
    {
        foreach (bool isInput in new[] { true, false })
            foreach (CircuitPart part in design.GetPins(isInput))
                yield return new Pin { Part = part.Id, IsInput = isInput, Key = (isInput ? "In_" : "Out_") + part.Id };
    }

    protected override string GetName(Pin pin) => Design.Find(pin.Part) is { Text: { Length: > 0 } text } ? text : $"Number {pin.Part}";
    protected override void SetInput(Pin pin, float value) => Runner.SetInput(Runner.Root.Gates[pin.Part], value);

    protected override void WriteState() => Runner.WriteState(state);
    protected override void ReadState() => Runner.ReadState(state);
}
