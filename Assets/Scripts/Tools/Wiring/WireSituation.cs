using UnityEngine;

// What the player is doing with a wire in this frame. Decides what lights up, how the wire looks and the hint.
public struct WireSituation
{
    public WirePick Start;         // nothing picked yet if it is none
    public WirePick Target;        // what a click would pick
    public Build Unwired;          // a building under the cursor that doesn't use wires, or null
    public Wire Pointed;           // a wire that can be turned around, or null

    // Of the wires between the start and the target
    public WireProblem Problem;
    public int WireCount;
    public NodeColor Color;        // of the wire, if it is a single one
    public PowerNode TargetNode;   // where the first wire goes to, or null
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
        Problem == other.Problem && WireCount == other.WireCount && Color == other.Color &&
        HasLooseEnd == other.HasLooseEnd && IsTooLong == other.IsTooLong &&
        IsHeld == other.IsHeld && IsStartPressed == other.IsStartPressed &&
        IsChainHeld == other.IsChainHeld && IsJustWired == other.IsJustWired;

    public string GetHint()
    {
        if (Start.IsNone && Pointed != null) return GetPointedHint();
        if (!Target.IsNone) return Start.IsNone ? GetStartHint() : GetTargetHint();
        if (Unwired != null) return $"The {Unwired.Definition.Title} doesn't use wires";
        if (Start.IsNone) return "Click a building to start a wire, or drag from one to another";
        if (IsTooLong) return $"Longer than {Start.Build.Definition.Power.Reach:0} m, put a pole in between";
        return IsHeld
            ? "Let go on the building it goes to, right click to cancel"
            : "Click the building it goes to, right click to cancel";
    }

    // "the Battery", "blue of the Triple Pole" or "all colors of the Triple Pole"
    private static string Describe(WirePick pick)
    {
        string title = "the " + pick.Build.Definition.Title;
        if (pick.Build.PowerNodes.Length == 1) return title;
        if (pick.Node is PowerNode node) return $"{HUDTexts.GetName(node)} of {title}";
        return pick.Build.Definition.Power.HasWays ? title : "all colors of " + title;
    }

    private string GetPointedHint()
    {
        if (!Target.IsNone) return GetStartHint();
        return CanTurn
            ? $"Power goes to the {Pointed.To.Definition.Title}. R turns this wire around, Shift+R the whole line"
            : $"Power goes from the {Pointed.From.Definition.Title} to the {Pointed.To.Definition.Title}";
    }

    private string GetStartHint() => IsJustWired
        ? "Done. Click or drag from here for the next wire"
        : $"Click or drag to start a wire at {Describe(Target)}";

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
                return $"{click} to {way} {DescribeTarget()}, {next}";
            case WireProblem.SameBuilding:
                return IsHeld && IsStartPressed
                    ? "Drag to another building, or let go and click one"
                    : "Click it again to cancel";
            case WireProblem.AlreadyConnected:
                return $"Already connected. {click} to remove {(WireCount == 1 ? "this wire" : $"these {WireCount} wires")}" +
                    (CanTurn ? ", R to turn" : "");
            case WireProblem.TooFar:
                float reach = WireRules.GetReach(Start.Build.Definition.Power, Target.Build.Definition.Power);
                return $"Too far, this wire can be {reach:0} m. Put a pole in between";
            case WireProblem.BothGive:
                return "Both only give power. Wire them to a pole, a battery or a machine";
            case WireProblem.BothTake:
                return "Both only take power. Wire them to a pole, a battery or a generator";
            case WireProblem.WrongVoltage:
                return "High voltage needs a Substation in between";
            case WireProblem.OtherColor:
                return Start.Color == NodeColor.None
                    ? "They have no color in common"
                    : $"A {HUDTexts.GetName(Start.Color)} wire only goes to {HUDTexts.GetName(Start.Color)}";
            default:
                return $"The {Target.Build.Definition.Title} doesn't use wires";
        }
    }

    private string DescribeTarget()
    {
        string title = "the " + Target.Build.Definition.Title;
        if (Target.Build.Definition.Power.HasWays && TargetNode != null) title = $"{HUDTexts.GetName(TargetNode)} of {title}";
        if (WireCount > 1) return $"{title} with {WireCount} wires";
        return Color == NodeColor.None ? title : $"{title} with {HUDTexts.GetName(Color)}";
    }
}
