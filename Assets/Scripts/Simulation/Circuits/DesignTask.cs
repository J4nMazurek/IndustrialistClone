using System;
using System.Collections.Generic;
using UnityEngine;

// Something the player draws in an editor: a circuit board or a control panel. What has to be connected to the factory is
// a signal, so data cables fit on it.
public abstract class DesignTask : BuildTask
{
    [field: NotSaved] public CircuitDesign Design { get; private set; }   // never changed, only replaced (SetDesign)

    // For a save
    private string design = "";
    protected readonly List<float> state = new();

    [NotSaved] private ControlBoard board;   // null until somebody asks for it
    [NotSaved] private readonly List<string> keys = new();   // of the signals of the design

    protected DesignTask(Build build) : base(build) { }

    public override bool CanSwitchOff => false;
    public override bool TellsStatus => false;
    public override BuildStatus Status => BuildStatus.Working;

    public virtual int MostGates => int.MaxValue;
    public abstract string FileEnding { get; }        // of the files with saved ones, see BlueprintFiles

    // Makes it work. What it had goes on where it was, unless it was just loaded.
    protected abstract void Run(CircuitDesign design, bool isNew);

    // The gate that runs for a part, inside the chips of the path. Null = there is none.
    public abstract Gate FindGate(IReadOnlyList<int> path, int part);

    // What comes out of a pin
    public abstract float GetValue(IReadOnlyList<int> path, int part, string pin);

    // Buttons and switches that are drawn on it. A button stays in until LetGo.
    public virtual void Press(IReadOnlyList<int> path, int part) { }
    public virtual void LetGo(IReadOnlyList<int> path, int part) { }

    protected abstract void WriteState();
    protected abstract void ReadState();

    // An empty one of the right size
    protected abstract CircuitDesign CreateEmpty();

    protected void Start() => Use(CreateEmpty(), true);

    // Only WorldController calls this, so it can be undone
    public void SetDesign(CircuitDesign wanted)
    {
        Use(wanted, false);
        if (board != null) MatchSignals();
    }

    private void Use(CircuitDesign wanted, bool isNew)
    {
        Design = wanted;
        Run(wanted, isNew);
    }

    // ---- Signals ----

    // One connection to the factory
    public struct Pin
    {
        public int Part;
        public int Index;        // of the input or output of its gate
        public bool IsInput;
        public string Key;
    }

    // In the order of the lists
    public abstract IEnumerable<Pin> GetPins(CircuitDesign design);
    protected abstract string GetName(Pin pin);
    protected virtual void SetInput(Pin pin, float value) => FindGate(Array.Empty<int>(), pin.Part).In[pin.Index] = value;

    // Data cables to other ones would lose their end
    public HashSet<string> GetKeys(CircuitDesign design)
    {
        HashSet<string> all = new();
        foreach (Pin pin in GetPins(design)) all.Add(pin.Key);
        return all;
    }

    public override void AddTo(ControlBoard controlBoard)
    {
        board = controlBoard;
        MatchSignals();
    }

    // The ones that stay are the same objects as before, because data cables hold on to them
    private void MatchSignals()
    {
        HashSet<string> wanted = GetKeys(Design);
        foreach (string key in keys)
            if (!wanted.Contains(key)) board.RemoveSignal(key);
        keys.Clear();
        foreach (Pin pin in GetPins(Design))
        {
            keys.Add(pin.Key);
            if (board.TryGetSignal(pin.Key, out _)) continue;
            Pin own = pin;
            if (pin.IsInput) Pins.AddInput(board, () => GetName(own), () => Read(own), value => SetInput(own, value), pin.Key);
            else Pins.AddOutput(board, () => GetName(own), () => Read(own), pin.Key);
        }
        AddParts(board);
    }

    // For what is on the model
    protected virtual void AddParts(ControlBoard board) { }

    protected bool IsWired(string key) => board != null && board.TryGetSignal(key, out Signal signal) && signal.IsWired;

    private float Read(Pin pin)
    {
        Gate gate = FindGate(Array.Empty<int>(), pin.Part);
        if (gate == null) return 0f;
        return pin.IsInput ? gate.In[pin.Index] : gate.Out[pin.Index];
    }

    // ---- Copying and saving ----

    public override object CopySettings() => Design;
    public override void PasteSettings(object settings) => SetDesign((CircuitDesign)settings);

    public override void PrepareSaving()
    {
        design = Design.Parts.Count > 0 ? CircuitText.Write(Design) : "";
        state.Clear();
        WriteState();
    }

    public override void FinishLoading()
    {
        if (!CircuitText.TryRead(design, out CircuitDesign saved, out _)) return;
        CircuitDesign empty = CreateEmpty();
        (saved.Size, saved.Plates) = (empty.Size, empty.Plates);   // what fits on it is up to the definition
        Use(saved, true);
        ReadState();
    }
}
