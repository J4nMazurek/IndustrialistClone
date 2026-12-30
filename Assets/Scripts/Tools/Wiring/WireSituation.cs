using UnityEngine;

// What the player is doing with a wire in this frame. Decides what lights up, how the wire looks and the hint.
public struct WireSituation
{
    public Build Start;            // null = nothing picked yet
    public Build Target;           // what a click would pick, or null
    public Build Unwired;          // a building under the cursor that doesn't use wires, or null
    public Wire Pointed;           // a wire that can be turned around, or null

    // Of a wire between the start and the target
    public WireProblem Problem;
    public Voltage AtStart;
    public Voltage AtTarget;
    public bool IsBackwards;       // power goes to the start
    public bool CanTurn;           // this wire, or the one it points at, can also go the other way

    // Without a target the wire goes to the cursor
    public bool HasLooseEnd;
    public bool IsTooLong;
    public Vector3 LooseEnd;       // on the ground

    public bool IsHeld;
    public bool IsStartPressed;    // the button went down on the start
    public bool IsChainHeld;
    public bool IsJustWired;       // the target just got or lost its wire

    // Apart from where the loose end is
    public bool IsSameAs(WireSituation other) =>
        Start == other.Start && Target == other.Target && Unwired == other.Unwired &&
        Pointed == other.Pointed && IsBackwards == other.IsBackwards && CanTurn == other.CanTurn &&
        Problem == other.Problem && AtStart == other.AtStart && AtTarget == other.AtTarget &&
        HasLooseEnd == other.HasLooseEnd && IsTooLong == other.IsTooLong &&
        IsHeld == other.IsHeld && IsStartPressed == other.IsStartPressed &&
        IsChainHeld == other.IsChainHeld && IsJustWired == other.IsJustWired;

    public string GetHint()
    {
        if (Start == null && Pointed != null) return GetPointedHint();
        if (Target != null) return Start == null ? GetStartHint() : GetTargetHint();
        if (Unwired != null) return $"The {Unwired.Definition.Title} doesn't use wires";
        if (Start == null) return "Click a building to start a wire, or drag from one to another";
        if (IsTooLong) return $"Longer than {Start.Definition.Power.Reach:0} m, only something with a bigger reach fits here";
        return IsHeld
            ? "Let go on the building it goes to, right click to cancel"
            : "Click the building it goes to, right click to cancel";
    }

    private string GetPointedHint()
    {
        if (!CanTurn)
            return Target == null
                ? $"Power goes from the {Pointed.From.Definition.Title} to the {Pointed.To.Definition.Title}"
                : GetStartHint();
        return Target == null
            ? $"Power goes to the {Pointed.To.Definition.Title}. R turns this wire around, Shift+R the whole line"
            : "Click to start a wire here. R turns the blue wire around, Shift+R the whole line";
    }

    private string GetStartHint() => IsJustWired
        ? "Done. Click or drag from here for the next wire"
        : $"Click to start a wire at the {Target.Definition.Title}, or drag it to another building";

    private string GetTargetHint()
    {
        if (IsJustWired) return "Done. Click the next building, or let go of Shift to stop";

        string click = IsHeld ? "Let go" : "Click";
        switch (Problem)
        {
            case WireProblem.None:
                string way = IsBackwards ? "get power from" : "send power to";
                string next = IsChainHeld ? "and carry on"
                    : CanTurn ? "R to turn it around, Shift to carry on" : "hold Shift to carry on";
                return $"{click} to {way} the {Target.Definition.Title}, {next}";
            case WireProblem.SameBuilding:
                return IsHeld && IsStartPressed
                    ? "Drag to another building, or let go and click one"
                    : "Click it again to cancel";
            case WireProblem.AlreadyConnected:
                return $"Already connected. {click} to remove this wire" + (CanTurn ? ", R to turn it around" : "");
            case WireProblem.TooFar:
                float reach = WireRules.GetReach(Start.Definition.Power, Target.Definition.Power);
                return $"Too far, this wire can be {reach:0} m. Put a pole in between";
            case WireProblem.BothGive:
                return "Both only give power. Wire them to a pole, a battery or a machine";
            case WireProblem.BothTake:
                return "Both only take power. Wire them to a pole, a battery or a generator";
            case WireProblem.WrongVoltage:
                return "High voltage needs a Substation in between";
            default:
                return $"The {Target.Definition.Title} doesn't use wires";
        }
    }
}
