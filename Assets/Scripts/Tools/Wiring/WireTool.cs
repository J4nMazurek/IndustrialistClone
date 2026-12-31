using System.Collections.Generic;
using UnityEngine;

// Hanging wires. Click one building and then another, or drag from one to the other. Power goes the way you click,
// and R turns a wire around. On a node of a pole you get a wire of that color, on the pole itself all of its colors.
// Doing the same between two that are connected takes the wires away. With shift held the next wire starts right away.
// Sits on "Construction tools".
public class WireTool : ConstructionTool
{
    [SerializeField] private WireTargetFinder targetFinder = new();
    [SerializeField] private WirePicker wirePicker = new();
    [Tooltip("How high above the ground the loose end of a wire hangs at the cursor, in metres.")]
    [SerializeField, Min(0f)] private float looseEndHeight = 1f;

    private WirePick start;
    private bool isChained;          // the start was the end of the wire before, because shift is held
    private bool isStartPressed;     // the button went down on the start, so it can be dragged to the other end
    private bool isTurned;           // R was pressed, so this wire goes the other way
    private WirePick justWired;      // a second click on it by accident doesn't undo the wire

    // Between the start and the target
    private readonly List<(WireEnd atStart, WireEnd atTarget)> added = new();   // what a click would hang
    private readonly List<Wire> existing = new();                               // what is there already

    private WireSituation shown;
    private int shownRevision = -1;  // -1 = nothing is showing
    private readonly List<GameObject> markedWires = new();
    private readonly List<WireLine> lines = new();
    private readonly List<WireArrows> arrows = new();

    private readonly List<LitNode> lights = new();
    private readonly List<WireEnd> reachable = new();   // kept until something changes, it goes through all buildings
    private WirePick reachableFrom;
    private int reachableRevision = -1;

    public override XRayFocus Focus => XRayFocus.Power;
    public override bool IsBusy => base.IsBusy || !start.IsNone;

    public override void StopTool()
    {
        base.StopTool();
        start = default;
        justWired = default;
        isChained = false;
        isStartPressed = false;
        isTurned = false;
        added.Clear();
        existing.Clear();
        shownRevision = -1;
        shown = default;
        reachable.Clear();
        reachableFrom = default;
        reachableRevision = -1;
        targetFinder.Forget();
    }

    public override void UpdateTool()
    {
        PressState press = Pointer.ReadPress();
        if (Pointer.IsRightClicked)
        {
            if (start.IsNone)
            {
                Finish();
                return;
            }
            start = default;
            isTurned = false;
            Pointer.DropPress();
            press = PressState.None;
        }
        if (isChained && press == PressState.None && !Pointer.IsChainHeld) start = default;
        if (start.IsNone) isChained = false;

        Build unwired = null;
        WirePick target = Pointer.IsOverHUD ? default : targetFinder.Find(World, Pointer, start, out unwired);
        if (target.Build != justWired.Build) justWired = default;
        if (press == PressState.Started) PickStart(target);

        WireProblem problem = FindWires(target);
        Wire pointed = FindPointedWire(target);
        if (Pointer.IsRotatePressed) Turn(pointed, target);

        WireSituation situation = Describe(target, problem, unwired, pointed, press);
        Show(situation);

        if (press == PressState.Started && target.IsNone && unwired != null) Effects.Refuse();
        if (press == PressState.Released) FinishPress(situation);
    }

    private void PickStart(WirePick target)
    {
        isStartPressed = start.IsNone && !target.IsNone;
        if (!isStartPressed) return;
        start = target;
        justWired = default;
        isTurned = false;
    }

    private WireProblem FindWires(WirePick target)
    {
        if (!start.IsNone && !target.IsNone) return WireRules.Check(start, target, added, existing);
        added.Clear();
        existing.Clear();
        return WireProblem.None;
    }

    private Wire FindPointedWire(WirePick target)
    {
        if (!start.IsNone) return added.Count == 0 && existing.Count > 0 ? existing[0] : null;
        return !Pointer.IsOverHUD && wirePicker.TryFind(World, out Wire wire) ? wire : null;
    }

    // The wire that is there, or the one that is being drawn
    private void Turn(Wire pointed, WirePick target)
    {
        if (pointed != null ? !WireDirection.CanTurn(pointed) : !CanTurnNew(target))
        {
            Effects.Refuse();
            return;
        }
        if (pointed == null) isTurned = !isTurned;
        else if (Pointer.IsChainHeld)
            foreach (Wire wire in WireDirection.FindLine(pointed)) WorldController.TurnAround(wire);
        else if (start.IsNone) WorldController.TurnAround(pointed);
        else
            foreach (Wire wire in existing) WorldController.TurnAround(wire);
    }

    private bool CanTurnNew(WirePick target)
    {
        if (start.IsNone || target.IsNone) return false;
        if (added.Count == 0) return WireRules.CanSend(start.Build, target.Build) && WireRules.CanSend(target.Build, start.Build);
        (PowerNode from, PowerNode to) = (added[0].atStart.Node, added[0].atTarget.Node);
        return WireRules.CanSend(from, to) && WireRules.CanSend(to, from);
    }

    private bool IsBackwards(WirePick target) => added.Count > 0
        ? WireRules.IsBackwards(added[0].atStart.Node, added[0].atTarget.Node, isTurned)
        : WireRules.IsBackwards(start.Build, target.Build, isTurned);

    private WireSituation Describe(WirePick target, WireProblem problem, Build unwired, Wire pointed, PressState press)
    {
        WireSituation situation = new()
        {
            Start = start,
            Target = target,
            Problem = problem,
            WireCount = added.Count > 0 ? added.Count : existing.Count,
            Color = added.Count == 1 ? Wire.GetColor(added[0].atStart.Node, added[0].atTarget.Node) : NodeColor.None,
            TargetNode = added.Count > 0 ? added[0].atTarget.Node : null,
            Unwired = unwired,
            Pointed = pointed,
            IsHeld = press is PressState.Started or PressState.Held,
            CanTurn = pointed != null ? WireDirection.CanTurn(pointed) : CanTurnNew(target),
            IsStartPressed = isStartPressed,
            IsChainHeld = Pointer.IsChainHeld,
            IsJustWired = !justWired.IsNone
        };
        if (start.IsNone) return situation;

        if (!target.IsNone) situation.IsBackwards = IsBackwards(target);
        else if (!Pointer.IsOverHUD && Pointer.TryGetGroundPoint(out situation.LooseEnd))
        {
            situation.HasLooseEnd = true;
            situation.IsTooLong = Wire.GetDistance(GetCenter(start.Build), situation.LooseEnd) > start.Build.Definition.Power.Reach;
        }
        return situation;
    }

    // ---- Connecting ----

    private void FinishPress(WireSituation situation)
    {
        if (start.IsNone || situation.Target.IsNone) return;                     // a drag that missed keeps its start
        if (isStartPressed && situation.Target.Build == start.Build) return;     // that was the first click
        if (situation.Target.Build != justWired.Build) Connect(situation);
    }

    private void Connect(WireSituation situation)
    {
        WirePick next = GetNextPick(situation.Target);
        switch (situation.Problem)
        {
            case WireProblem.SameBuilding:
                start = default;
                return;
            case WireProblem.AlreadyConnected:
                foreach (Wire wire in existing) WorldController.Remove(wire.InstanceID);
                break;
            case WireProblem.None when !World.Wallet.CanPay(Costs.OfWires(added)):
                Effects.Refuse();
                return;
            case WireProblem.None:
                foreach ((WireEnd atStart, WireEnd atTarget) in added)
                    if (situation.IsBackwards) WorldController.TryConnect(atTarget, atStart, out _);
                    else WorldController.TryConnect(atStart, atTarget, out _);
                break;
            default:
                Effects.Refuse();
                return;
        }
        justWired = next;
        isTurned = false;
        PickNextStart(next);
    }

    // A line of one color goes on with that color, also if the player pointed at the whole pole
    private WirePick GetNextPick(WirePick target)
    {
        if (target.Build.Definition.Power.HasWays) return WirePick.AllOf(target.Build);   // on with a way out
        bool isOneColor = added.Count == 1 && !(start.IsAll && target.IsAll);
        return isOneColor ? WirePick.One(added[0].atTarget) : target;
    }

    // Several machines on one pole is as common as a line of poles, so a pole keeps the wire for the
    // next machine and passes it on to the next pole. No other wire can start at a machine.
    private void PickNextStart(WirePick target)
    {
        isChained = Pointer.IsChainHeld;
        if (!isChained) start = default;
        else if (target.Build.Definition.Power.CanPassOn && (!IsPole(start.Build) || IsPole(target.Build))) start = target;
    }

    private static bool IsPole(Build build) => build.Definition.Power.Role == PowerRole.Pole;

    // ---- Showing ----

    // Only what changed since the last frame. While the wire hangs on the cursor, that is mostly just its end.
    private void Show(WireSituation now)
    {
        bool hasChanged = shownRevision != World.Revision || !now.IsSameAs(shown);
        bool hasMoved = now.HasLooseEnd && now.LooseEnd != shown.LooseEnd;
        shown = now;
        shownRevision = World.Revision;

        if (hasChanged)
        {
            LightUpNodes(now);
            ShowReach(now);
            ShowPointedWires(now);
            ShowArrows(now);
            Hint = now.GetHint();
            Cost = GetCost(now);
        }
        if (hasChanged || hasMoved) ShowWires(now);
    }

    private long GetCost(WireSituation now)
    {
        if (now.IsJustWired || now.Start.IsNone) return 0;
        if (now.Problem == WireProblem.None) return Costs.OfWires(added);
        long refund = 0;
        if (now.Problem == WireProblem.AlreadyConnected)
            foreach (Wire wire in existing) refund += Costs.GetRefund(wire);
        return -refund;
    }

    // The start, what the player points at, and everything a wire from the start can go to
    private void LightUpNodes(WireSituation now)
    {
        lights.Clear();
        AddLights(now.Start, NodeLight.Selected);
        if (!now.Target.IsNone && now.Target.Build != now.Start.Build)
        {
            bool isPossible = now.Problem is WireProblem.None or WireProblem.AlreadyConnected || now.IsJustWired;
            if (added.Count == 0) AddLights(now.Target, isPossible ? NodeLight.Possible : NodeLight.Refused);
            foreach ((_, WireEnd atTarget) in added)
                lights.Add(new LitNode(atTarget, isPossible ? NodeLight.Selected : NodeLight.Refused));
        }

        FindReachable();
        foreach (WireEnd end in reachable)
            if (end.Build != now.Target.Build) lights.Add(new LitNode(end, NodeLight.Possible));
        XRay.LightUp(lights);
    }

    private void AddLights(WirePick pick, NodeLight light)
    {
        if (pick.IsNone) return;
        for (int point = 0; point < pick.Build.Definition.Power.Points.Length; point++)
        {
            WireEnd end = new(pick.Build, point);
            if (pick.Includes(end)) lights.Add(new LitNode(end, light));
        }
    }

    private void FindReachable()
    {
        if (reachableFrom == start && reachableRevision == World.Revision) return;
        reachableFrom = start;
        reachableRevision = World.Revision;
        reachable.Clear();
        if (start.IsNone) return;
        foreach (Build build in World.Builds.Values)
            for (int point = 0; point < build.Definition.Power.Points.Length; point++)
            {
                WireEnd end = new(build, point);
                if (WireRules.CanReach(start, end)) reachable.Add(end);
            }
    }

    // Something that reaches further than the start makes the ring bigger while you point at it
    private void ShowReach(WireSituation now)
    {
        Build center = now.Start.Build ?? now.Target.Build;
        if (center == null)
        {
            Preview.HideReach();
            return;
        }
        PowerDefinition power = center.Definition.Power;
        float reach = now.Target.IsNone ? power.Reach : WireRules.GetReach(power, now.Target.Build.Definition.Power);
        Preview.ShowReach(GetCenter(center), reach);
    }

    // While the voltage isn't decided yet, it takes the first one the building has
    private static Vector3 GetCenter(Build build) => build.GetWireCenter(build.Definition.Power.Points[0].Voltage);

    // The wires that a click would take away turn red, one that can only be turned around is blue
    private void ShowPointedWires(WireSituation now)
    {
        bool isDoomed = now.Problem == WireProblem.AlreadyConnected;
        markedWires.Clear();
        if (now.Start.IsNone) Mark(now.Pointed);
        else if (isDoomed && !now.IsJustWired)
            foreach (Wire wire in existing) Mark(wire);

        if (markedWires.Count > 0) Preview.Highlight(markedWires, isDoomed);
        else Preview.HideHighlight();
    }

    private void Mark(Wire wire)
    {
        if (wire != null && WorldController.Models.TryGetModel(wire.InstanceID, out GameObject model)) markedWires.Add(model);
    }

    // From the start to the target, or to the cursor if there is none
    private void ShowWires(WireSituation now)
    {
        lines.Clear();
        Voltage voltage = Voltage.Normal;
        bool isPossible = now.Problem == WireProblem.None && !now.IsTooLong;
        if (now.HasLooseEnd)
            for (int point = 0; point < now.Start.Build.Definition.Power.Points.Length; point++)
            {
                WireEnd end = new(now.Start.Build, point);
                if (now.Start.Includes(end)) lines.Add(new WireLine(end.Position, now.LooseEnd + Vector3.up * looseEndHeight));
            }
        else if (added.Count > 0)
        {
            voltage = added[0].atStart.Voltage;
            foreach ((WireEnd atStart, WireEnd atTarget) in added) lines.Add(WireLine.Between(atStart, atTarget));
        }
        else if (!now.Start.IsNone && !now.Target.IsNone &&
            now.Problem is not (WireProblem.SameBuilding or WireProblem.AlreadyConnected))
            lines.Add(new WireLine(GetCenter(now.Start.Build), GetCenter(now.Target.Build)));
        Preview.ShowWire(lines, voltage, isPossible);
    }

    // On the wires that are being drawn, or on the ones the player points at. They also show without x-ray.
    private void ShowArrows(WireSituation now)
    {
        arrows.Clear();
        if (now.Start.IsNone && now.Pointed != null) arrows.Add(WireArrows.Of(now.Pointed));
        foreach (Wire wire in existing)
            if (now.Problem == WireProblem.AlreadyConnected) arrows.Add(WireArrows.Of(wire));
        if (now.Problem == WireProblem.None)
            foreach ((WireEnd atStart, WireEnd atTarget) in added)
                arrows.Add(now.IsBackwards ? WireArrows.Between(atTarget, atStart) : WireArrows.Between(atStart, atTarget));
        XRay.ShowDirections(arrows);
    }
}
