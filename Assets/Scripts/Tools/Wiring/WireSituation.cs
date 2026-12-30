using UnityEngine;

// What the player is doing with a wire in this frame. Decides what lights up, how the wire looks and the hint.
public struct WireSituation
{
    public Build Start;            // null = nothing picked yet
    public Build Target;           // what a click would pick, or null
    public Build Unwired;          // a building under the cursor that doesn't use wires, or null

    // Of a wire between the start and the target
    public WireProblem Problem;
    public Voltage AtStart;
    public Voltage AtTarget;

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
        Problem == other.Problem && AtStart == other.AtStart && AtTarget == other.AtTarget &&
        HasLooseEnd == other.HasLooseEnd && IsTooLong == other.IsTooLong &&
        IsHeld == other.IsHeld && IsStartPressed == other.IsStartPressed &&
        IsChainHeld == other.IsChainHeld && IsJustWired == other.IsJustWired;

    public string GetHint()
    {
        if (Target != null) return Start == null ? GetStartHint() : GetTargetHint();
        if (Unwired != null) return $"The {Unwired.Definition.Title} doesn't use wires";
        if (Start == null) return "Click a building to start a wire, or drag from one to another";
        if (IsTooLong) return $"Longer than {Start.Definition.Power.Reach:0} m, only something with a bigger reach fits here";
        return IsHeld
            ? "Let go on the building it goes to, right click to cancel"
            : "Click the building it goes to, right click to cancel";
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
                return IsChainHeld ? $"{click} to connect and carry on" : $"{click} to connect, hold Shift to carry on";
            case WireProblem.SameBuilding:
                return IsHeld && IsStartPressed
                    ? "Drag to another building, or let go and click one"
                    : "Click it again to cancel";
            case WireProblem.AlreadyConnected:
                return $"Already connected. {click} to remove this wire";
            case WireProblem.TooFar:
                float reach = WireRules.GetReach(Start.Definition.Power, Target.Definition.Power);
                return $"Too far, this wire can be {reach:0} m. Put a pole in between";
            case WireProblem.WrongVoltage:
                return "High voltage needs a Substation in between";
            default:
                return $"The {Target.Definition.Title} doesn't use wires";
        }
    }
}
