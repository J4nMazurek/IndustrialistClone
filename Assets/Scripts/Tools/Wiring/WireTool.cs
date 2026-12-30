using System.Collections.Generic;
using UnityEngine;

// Hanging wires. Click one building and then another, or drag from one to the other. Doing the same between two
// that are connected takes the wire away. With shift held the next wire starts right away.
// Sits on "Construction tools".
public class WireTool : ConstructionTool
{
    [SerializeField] private WireTargetFinder targetFinder = new();
    [Tooltip("How high above the ground the loose end of a wire hangs at the cursor, in metres.")]
    [SerializeField, Min(0f)] private float looseEndHeight = 1f;

    private readonly Vector3[] looseEnd = new Vector3[1];
    private readonly GameObject[] doomedWire = new GameObject[1];

    private Build start;             // null = nothing picked yet
    private bool isChained;          // the start was the end of the wire before, because shift is held
    private bool isStartPressed;     // the button went down on the start, so it can be dragged to the other end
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
            Pointer.DropPress();
            press = PressState.None;
        }
        if (isChained && press == PressState.None && !Pointer.IsChainHeld) start = null;
        if (start == null) isChained = false;

        Build unwired = null;
        Build target = Pointer.IsOverHUD ? null : targetFinder.Find(World, Pointer, start, out unwired);
        if (target != justWired) justWired = null;
        if (press == PressState.Started) PickStart(target);

        WireSituation situation = Describe(target, unwired, press);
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
    }

    private WireSituation Describe(Build target, Build unwired, PressState press)
    {
        WireSituation situation = new()
        {
            Start = start,
            Target = target,
            Unwired = unwired,
            IsHeld = press is PressState.Started or PressState.Held,
            IsStartPressed = isStartPressed,
            IsChainHeld = Pointer.IsChainHeld,
            IsJustWired = justWired != null
        };
        if (start == null) return situation;

        if (target != null)
            situation.Problem = WireRules.Check(start, target, out situation.AtStart, out situation.AtTarget);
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
        if (target != justWired) Connect(target, situation.Problem);
    }

    private void Connect(Build target, WireProblem problem)
    {
        if (problem == WireProblem.SameBuilding)
        {
            start = null;
            return;
        }

        if (problem == WireProblem.AlreadyConnected) WorldController.Remove(GetWireTo(target).InstanceID);
        else if (problem != WireProblem.None || !WorldController.TryConnect(start, target))
        {
            Effects.Refuse();
            return;
        }
        justWired = target;
        PickNextStart(target);
    }

    // Several machines on one pole is as common as a line of poles, so a pole keeps the wire for the
    // next machine and passes it on to the next pole
    private void PickNextStart(Build target)
    {
        isChained = Pointer.IsChainHeld;
        if (!isChained) start = null;
        else if (!IsPole(start) || IsPole(target)) start = target;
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
            ShowDoomedWire(now);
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

    // The wire that a click would take away turns red
    private void ShowDoomedWire(WireSituation now)
    {
        bool isDoomed = now.Problem == WireProblem.AlreadyConnected && !now.IsJustWired;
        if (isDoomed && WorldController.Models.TryGetModel(GetWireTo(now.Target).InstanceID, out doomedWire[0]))
            Preview.Highlight(doomedWire, true);
        else Preview.HideHighlight();
    }

    // From the start to the target, or to the cursor if there is none
    private void ShowWire(WireSituation now)
    {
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
}
