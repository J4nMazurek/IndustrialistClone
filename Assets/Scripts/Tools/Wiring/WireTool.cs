using System.Collections.Generic;
using UnityEngine;

// Hanging wires. Click one building and then another, or drag from one to the other. Power goes the way you click,
// except where that can't be meant (WireDirection), and R turns a wire around. Doing the same between
// two that are connected takes the wire away. With shift held the next wire starts right away.
// Sits on "Construction tools".
public class WireTool : ConstructionTool
{
    [SerializeField] private WireTargetFinder targetFinder = new();
    [SerializeField] private WirePicker wirePicker = new();
    [Tooltip("How high above the ground the loose end of a wire hangs at the cursor, in metres.")]
    [SerializeField, Min(0f)] private float looseEndHeight = 1f;

    private readonly Vector3[] looseEnd = new Vector3[1];
    private readonly GameObject[] markedWire = new GameObject[1];
    private readonly List<(Vector3 from, Vector3 to)> directions = new();   // of the power

    private Build start;             // null = nothing picked yet
    private bool isChained;          // the start was the end of the wire before, because shift is held
    private bool isStartPressed;     // the button went down on the start, so it can be dragged to the other end
    private bool isTurned;           // R was pressed, so this wire goes the other way
    private Build justWired;         // a second click on it by accident doesn't undo the wire

    private WireSituation shown;
    private int shownRevision = -1;  // -1 = nothing is showing

    private readonly List<(Build build, NodeLight light)> lights = new();
    private readonly List<Build> reachable = new();   // kept until something changes, it goes through all buildings
    private Build reachableFrom;
    private int reachableRevision = -1;

    public override XRayFocus Focus => XRayFocus.Power;
    public override bool IsBusy => base.IsBusy || start != null;

    public override void StopTool()
    {
        base.StopTool();
        start = null;
        justWired = null;
        isChained = false;
        isStartPressed = false;
        isTurned = false;
        shownRevision = -1;
        shown = default;
        reachable.Clear();
        reachableFrom = null;
        reachableRevision = -1;
        targetFinder.Forget();
    }

    public override void UpdateTool()
    {
        PressState press = Pointer.ReadPress();
        if (Pointer.IsRightClicked)
        {
            if (start == null)
            {
                Finish();
                return;
            }
            start = null;
            isTurned = false;
            Pointer.DropPress();
            press = PressState.None;
        }
        if (isChained && press == PressState.None && !Pointer.IsChainHeld) start = null;
        if (start == null) isChained = false;

        Build unwired = null;
        Build target = Pointer.IsOverHUD ? null : targetFinder.Find(World, Pointer, start, out unwired);
        if (target != justWired) justWired = null;
        if (press == PressState.Started) PickStart(target);

        Wire pointed = FindPointedWire(target);
        if (Pointer.IsRotatePressed) Turn(pointed, target);

        WireSituation situation = Describe(target, unwired, pointed, press);
        Show(situation);

        if (press == PressState.Started && target == null && unwired != null) Effects.Refuse();
        if (press == PressState.Released) FinishPress(situation);
    }

    private void PickStart(Build target)
    {
        isStartPressed = start == null && target != null;
        if (!isStartPressed) return;
        start = target;
        justWired = null;
        isTurned = false;
    }

    private Wire FindPointedWire(Build target)
    {
        if (start != null) return target != null ? GetWireTo(target) : null;
        return !Pointer.IsOverHUD && wirePicker.TryFind(World, out Wire wire) ? wire : null;
    }

    // The wire that is there, or the one that is being drawn
    private void Turn(Wire pointed, Build target)
    {
        if (pointed != null ? !WireDirection.CanTurn(pointed) : !CanTurnNew(target))
        {
            Effects.Refuse();
            return;
        }
        if (pointed == null) isTurned = !isTurned;
        else if (!Pointer.IsChainHeld) WorldController.TurnAround(pointed);
        else
            foreach (Wire wire in WireDirection.FindLine(pointed)) WorldController.TurnAround(wire);
    }

    private bool CanTurnNew(Build target) =>
        start != null && target != null && WireRules.CanSend(start, target) && WireRules.CanSend(target, start);

    private WireSituation Describe(Build target, Build unwired, Wire pointed, PressState press)
    {
        WireSituation situation = new()
        {
            Start = start,
            Target = target,
            Unwired = unwired,
            Pointed = pointed,
            IsHeld = press is PressState.Started or PressState.Held,
            CanTurn = pointed != null ? WireDirection.CanTurn(pointed) : CanTurnNew(target),
            IsStartPressed = isStartPressed,
            IsChainHeld = Pointer.IsChainHeld,
            IsJustWired = justWired != null
        };
        if (start == null) return situation;

        if (target != null)
        {
            situation.Problem = WireRules.Check(start, target, out situation.AtStart, out situation.AtTarget);
            bool isBackwards = WireDirection.IsBackwards(start, target);
            situation.IsBackwards = situation.CanTurn ? isBackwards != isTurned : isBackwards;
        }
        else if (!Pointer.IsOverHUD && Pointer.TryGetGroundPoint(out situation.LooseEnd))
        {
            situation.HasLooseEnd = true;
            situation.IsTooLong =
                Wire.GetDistance(WirePoints.GetAnyCenter(start), situation.LooseEnd) > start.Definition.Power.Reach;
        }
        return situation;
    }

    // ---- Connecting ----

    private void FinishPress(WireSituation situation)
    {
        Build target = situation.Target;
        if (start == null || target == null) return;        // a drag that missed keeps its start
        if (isStartPressed && target == start) return;      // that was the first click
        if (target != justWired) Connect(situation);
    }

    private void Connect(WireSituation situation)
    {
        Build target = situation.Target;
        WireProblem problem = situation.Problem;
        if (problem == WireProblem.SameBuilding)
        {
            start = null;
            return;
        }

        if (problem == WireProblem.AlreadyConnected) WorldController.Remove(GetWireTo(target).InstanceID);
        else if (problem != WireProblem.None || !TryHang(target, situation.IsBackwards))
        {
            Effects.Refuse();
            return;
        }
        justWired = target;
        isTurned = false;
        PickNextStart(target);
    }

    private bool TryHang(Build target, bool isBackwards) =>
        isBackwards ? TryConnect(target, start) : TryConnect(start, target);

    // Several machines on one pole is as common as a line of poles, so a pole keeps the wire for the
    // next machine and passes it on to the next pole. No other wire can start at a machine.
    private void PickNextStart(Build target)
    {
        isChained = Pointer.IsChainHeld;
        if (!isChained) start = null;
        else if (target.Definition.Power.CanPassOn && (!IsPole(start) || IsPole(target))) start = target;
    }

    private static bool IsPole(Build build) => build.Definition.Power.Role == PowerRole.Pole;

    private Wire GetWireTo(Build target)
    {
        foreach (Wire wire in start.Wires)
            if (wire.GetOther(start) == target) return wire;
        return null;
    }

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
            ShowPointedWire(now);
            Hint = now.GetHint();
        }
        if (hasChanged || hasMoved) ShowWire(now);
    }

    // The start, what the player points at, and everything a wire from the start can go to
    private void LightUpNodes(WireSituation now)
    {
        lights.Clear();
        if (now.Start != null) lights.Add((now.Start, NodeLight.Selected));
        if (now.Target != null && now.Target != now.Start)
        {
            bool isPossible = now.Problem == WireProblem.None || now.IsJustWired;
            lights.Add((now.Target, isPossible ? NodeLight.Possible : NodeLight.Refused));
        }

        FindReachable();
        foreach (Build build in reachable)
            if (build != now.Target) lights.Add((build, NodeLight.Possible));
        XRay.LightUp(lights);
    }

    private void FindReachable()
    {
        if (reachableFrom == start && reachableRevision == World.Revision) return;
        reachableFrom = start;
        reachableRevision = World.Revision;
        reachable.Clear();
        if (start == null) return;
        foreach (Build build in World.Builds.Values)
            if (WireRules.CanConnect(start, build)) reachable.Add(build);
    }

    // Something that reaches further than the start makes the ring bigger while you point at it
    private void ShowReach(WireSituation now)
    {
        Build center = now.Start ?? now.Target;
        if (center == null)
        {
            Preview.HideReach();
            return;
        }
        PowerDefinition power = center.Definition.Power;
        float reach = now.Target == null ? power.Reach : WireRules.GetReach(power, now.Target.Definition.Power);
        Preview.ShowReach(WirePoints.GetAnyCenter(center), reach);
    }

    // The wire that a click would take away turns red, one that can only be turned around is blue
    private void ShowPointedWire(WireSituation now)
    {
        bool isDoomed = now.Problem == WireProblem.AlreadyConnected;
        bool isMarked = now.Pointed != null && !(isDoomed && now.IsJustWired);
        if (isMarked && WorldController.Models.TryGetModel(now.Pointed.InstanceID, out markedWire[0]))
            Preview.Highlight(markedWire, isDoomed);
        else Preview.HideHighlight();
    }

    // From the start to the target, or to the cursor if there is none
    private void ShowWire(WireSituation now)
    {
        ShowDirection(now);
        if (now.HasLooseEnd)
        {
            looseEnd[0] = now.LooseEnd + Vector3.up * looseEndHeight;
            Preview.ShowWire(Wire.GetStrands(WirePoints.GetAny(now.Start), looseEnd), Voltage.Low, !now.IsTooLong);
            return;
        }

        bool hasNoWire = now.Start == null || now.Target == null ||
            now.Problem is WireProblem.SameBuilding or WireProblem.AlreadyConnected;
        if (hasNoWire) Preview.HideWire();
        else if (now.Problem is WireProblem.None or WireProblem.TooFar)
            Preview.ShowWire(
                Wire.GetStrands(now.Start.GetWirePoints(now.AtStart), now.Target.GetWirePoints(now.AtTarget)),
                WirePoints.GetHighest(now.AtStart, now.AtTarget), now.Problem == WireProblem.None);
        else
            Preview.ShowWire(Wire.GetStrands(WirePoints.GetAny(now.Start), WirePoints.GetAny(now.Target)),
                Voltage.Low, false);
    }

    // Arrows on the wire that is being drawn, or on the one the player points at. They also show without x-ray.
    private void ShowDirection(WireSituation now)
    {
        directions.Clear();
        if (now.Pointed != null) directions.Add(now.Pointed.Line);
        else if (now.Start != null && now.Target != null && now.Problem == WireProblem.None)
        {
            Vector3 atStart = now.Start.GetWireCenter(now.AtStart), atTarget = now.Target.GetWireCenter(now.AtTarget);
            directions.Add(now.IsBackwards ? (atTarget, atStart) : (atStart, atTarget));
        }
        XRay.ShowDirections(directions);
    }
}
