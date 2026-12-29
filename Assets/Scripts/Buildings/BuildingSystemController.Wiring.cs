using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Hanging wires, and finding the wire under the cursor
public partial class BuildingSystemController
{
    private bool pressPickedStart;   // the button went down on the start, so it can be dragged to the other end
    private Build justWired;         // a second click on it by accident doesn't undo the wire
    private (int start, int target, bool justWired, int revision)? shownWiring;
    private readonly List<(Build build, NodeLight light)> wireLights = new();
    private readonly List<Build> reachable = new();      // everything a wire from the start can go to
    private (int start, int revision)? foundReachable;
    private readonly List<(Build build, Vector3 point)> wireNodes = new();   // of every building
    private int wireNodesRevision = -1;

    public void StartWiring()
    {
        StopAll();
        IsWiring = true;
        startFrame = Time.frameCount;
        wireNodesRevision = -1;
    }

    // Click one building and then another to hang a wire between them, or drag from one to the other.
    // Doing the same between two that are connected takes the wire away.
    // With shift held the next wire starts right away, see Connect.
    void UpdateWiring()
    {
        Press press = ReadPress();
        if (RightClicked())
        {
            if (wireStart == null) { Finished?.Invoke(); return; }
            wireStart = null;
            pressedInWorld = false;
            press = Press.None;
        }
        if (wireChained && press == Press.None && !ChainHeld()) wireStart = null;
        if (wireStart == null) wireChained = false;

        Build unwired = null;
        Build target = PointerOverHUD ? null : GetWireTarget(out unwired);
        if (target != justWired) justWired = null;

        if (press == Press.Started)
        {
            pressPickedStart = wireStart == null && target != null;
            if (pressPickedStart)
            {
                wireStart = target;
                justWired = null;
            }
        }

        Voltage atStart = Voltage.Low, atTarget = Voltage.Low;
        WireProblem problem = wireStart == null || target == null ? WireProblem.None
            : worldController.world.CheckWire(wireStart, target, out atStart, out atTarget);
        ShowWiring(target, problem, atStart, atTarget);
        Hint = DescribeWiring(target, unwired, problem, press is Press.Started or Press.Held);

        if (press == Press.Started && target == null && unwired != null) worldController.Effects.Refuse();
        if (press != Press.Released || wireStart == null || target == null) return;   // a drag that missed keeps its start
        if (pressPickedStart && target == wireStart) return;                          // that was the first click
        if (target != justWired) Connect(target, problem);
    }

    private void Connect(Build target, WireProblem problem)
    {
        if (problem == WireProblem.SameBuilding)
        {
            wireStart = null;
            return;
        }

        if (problem == WireProblem.AlreadyConnected) worldController.Remove(GetWireTo(target).InstanceID);
        else if (problem != WireProblem.None || !worldController.TryConnect(wireStart, target))
        {
            worldController.Effects.Refuse();
            return;
        }
        justWired = target;

        // Several machines on one pole is as common as a line of poles, so a pole keeps the wire for the
        // next machine and passes it on to the next pole
        wireChained = ChainHeld();
        if (!wireChained) wireStart = null;
        else if (!IsPoleBuild(wireStart) || IsPoleBuild(target)) wireStart = target;

        static bool IsPoleBuild(Build build) => build.Definition.Power.Role == PowerRole.Pole;
    }

    private Wire GetWireTo(Build target)
    {
        foreach (Wire wire in wireStart.Wires)
            if (wire.GetOther(wireStart) == target) return wire;
        return null;
    }

    private void ShowWiring(Build target, WireProblem problem, Voltage atStart, Voltage atTarget)
    {
        var key = (wireStart?.InstanceID ?? 0, target?.InstanceID ?? 0, justWired != null, worldController.world.Revision);
        bool changed = shownWiring != key;
        shownWiring = key;

        if (changed)
        {
            LightUpNodes(target, problem);

            // Something that reaches further than the start makes the ring bigger while you point at it
            Build center = wireStart ?? target;
            if (center == null) PP.ShowReach(Vector3.zero, 0f);
            else PP.ShowReach(GetAnyWirePoint(center), target == null
                ? center.Definition.Power.Range
                : World.GetReach(center.Definition.Power, target.Definition.Power));

            // The wire that a click would take away
            GameObject model = null;
            if (problem == WireProblem.AlreadyConnected && justWired == null)
                worldController.TryGetModel(GetWireTo(target).InstanceID, out model);
            PP.Highlight(model);
        }
        if (changed || target == null) PreviewWire(target, problem, atStart, atTarget);
    }

    // Only the power nodes light up: the start, what you point at, and everything a wire from the start can go to
    private void LightUpNodes(Build target, WireProblem problem)
    {
        wireLights.Clear();
        if (wireStart != null) wireLights.Add((wireStart, NodeLight.Selected));
        if (target != null && target != wireStart)
            wireLights.Add((target, problem == WireProblem.None || justWired != null ? NodeLight.Possible : NodeLight.Refused));

        FindReachable();
        foreach (Build build in reachable)
            if (build != target) wireLights.Add((build, NodeLight.Possible));
        Blueprint.LightUp(wireLights);
    }

    private void FindReachable()
    {
        World world = worldController.world;
        var key = (wireStart?.InstanceID ?? 0, world.Revision);
        if (foundReachable == key) return;
        foundReachable = key;
        reachable.Clear();
        if (wireStart == null) return;
        foreach (Build build in world.BuildInstances.Values)
            if (build.Definition.Power.Points.Length > 0 && CanWire(wireStart, build)) reachable.Add(build);
    }

    // Shows the wire from the start to the target, or to the cursor if there is none
    private void PreviewWire(Build target, WireProblem problem, Voltage atStart, Voltage atTarget)
    {
        IReadOnlyList<Vector3> from = null, to = null;
        Voltage voltage = Voltage.Low;
        bool fits = problem == WireProblem.None;

        if (wireStart == null || problem is WireProblem.SameBuilding or WireProblem.AlreadyConnected) { }
        else if (target == null)
        {
            if (!PointerOverHUD && TryGetPlacementPoint(out Vector3 point))
            {
                from = GetAnyWirePoints(wireStart);
                to = new[] { point + Vector3.up };
                fits = GetFreeLength(point) <= wireStart.Definition.Power.Range;
            }
        }
        else if (problem is WireProblem.None or WireProblem.TooFar)
        {
            from = wireStart.GetWirePoints(atStart);
            to = target.GetWirePoints(atTarget);
            voltage = (Voltage)Mathf.Max((int)atStart, (int)atTarget);
        }
        else
        {
            from = GetAnyWirePoints(wireStart);
            to = GetAnyWirePoints(target);
        }

        PP.ShowWire(to == null ? null : Wire.GetStrands(from, to), WireModels.GetRadius(voltage), fits);
    }

    private float GetFreeLength(Vector3 point) => Wire.GetDistance(GetAnyWirePoint(wireStart), point);

    // The first voltage a building has
    private static Voltage GetAnyVoltage(Build build) => build.Definition.Power.Points[0].Voltage;
    private static IReadOnlyList<Vector3> GetAnyWirePoints(Build build) => build.GetWirePoints(GetAnyVoltage(build));
    private static Vector3 GetAnyWirePoint(Build build) => build.GetWireCenter(GetAnyVoltage(build));

    private string DescribeWiring(Build target, Build unwired, WireProblem problem, bool isHeld)
    {
        if (target == null && unwired != null) return $"The {unwired.Definition.Title} doesn't use wires";
        if (wireStart == null)
            return target == null ? "Click a building to start a wire, or drag from one to another"
                : justWired != null ? "Done. Click or drag from here for the next wire"
                : $"Click to start a wire at the {target.Definition.Title}, or drag it to another building";

        PowerDefinition power = wireStart.Definition.Power;
        if (target == null)
            return !PointerOverHUD && TryGetPlacementPoint(out Vector3 point) && GetFreeLength(point) > power.Range
                ? $"Longer than {power.Range:0} m, only something with a bigger reach fits here"
                : isHeld ? "Let go on the building it goes to, right click to cancel"
                : "Click the building it goes to, right click to cancel";
        if (justWired != null) return "Done. Click the next building, or let go of Shift to stop";

        string click = isHeld ? "Let go" : "Click";
        switch (problem)
        {
            case WireProblem.None:
                return ChainHeld() ? $"{click} to connect and carry on" : $"{click} to connect, hold Shift to carry on";
            case WireProblem.SameBuilding:
                return isHeld && pressPickedStart ? "Drag to another building, or let go and click one" : "Click it again to cancel";
            case WireProblem.AlreadyConnected:
                return $"Already connected. {click} to remove this wire";
            case WireProblem.TooFar:
                return $"Too far, this wire can be {World.GetReach(power, target.Definition.Power):0} m. Put a pole in between";
            case WireProblem.WrongVoltage:
                return "High voltage needs a Substation in between";
            default:
                return $"The {target.Definition.Title} doesn't use wires";
        }
    }

    // The building a click would pick. You can aim at the building or just near its power node, because poles
    // are thin. A node right under the cursor wins from the building behind it, and once a wire is started,
    // one that it can go to wins from one that it can't. unwired is a building under the cursor without power.
    private Build GetWireTarget(out Build unwired)
    {
        World world = worldController.world;
        unwired = null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null) return null;

        float pixel = Screen.height / 1080f, reach = 60f * pixel, best = float.MaxValue;
        Build closest = null;
        if (TryGetHit(out RaycastHit hit) && worldController.TryGetBuild(hit, out int instanceID, out _) &&
            world.BuildInstances.TryGetValue(instanceID, out Build aimed))
        {
            if (aimed.Definition.Power.Points.Length == 0) unwired = aimed;
            else
            {
                reach = 18f * pixel;
                closest = aimed;
                best = GetScore(aimed, reach);
            }
        }

        FindWireNodes();
        Vector2 cursor = Mouse.current.position.ReadValue();
        foreach ((Build build, Vector3 point) in wireNodes)
        {
            Vector3 onScreen = view.WorldToScreenPoint(point);
            float distance = Vector2.Distance(onScreen, cursor);
            if (onScreen.z <= 0f || distance >= reach) continue;
            float score = GetScore(build, distance);
            if (score >= best) continue;
            best = score;
            closest = build;
        }
        return closest;

        float GetScore(Build build, float distance) =>
            wireStart == null || build == wireStart || CanWire(wireStart, build) ? distance : distance + 10000f;
    }

    private void FindWireNodes()
    {
        World world = worldController.world;
        if (wireNodesRevision == world.Revision) return;
        wireNodesRevision = world.Revision;
        wireNodes.Clear();
        foreach (Build build in world.BuildInstances.Values)
            foreach (Voltage voltage in new[] { Voltage.Low, Voltage.Medium, Voltage.High })
                if (build.Definition.Power.Has(voltage)) wireNodes.Add((build, build.GetWireCenter(voltage)));
    }

    // The wire under the cursor. The ends don't count, because there you point at the building.
    private bool TryGetPointedWire(out Wire pointed)
    {
        pointed = null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null) return false;
        Vector2 cursor = Mouse.current.position.ReadValue();
        float best = 9f * Screen.height / 1080f;   // pixels

        const int steps = 12;
        foreach (Wire wire in worldController.world.Wires.Values)
            foreach ((Vector3 from, Vector3 to) in wire.Strands)
            {
                // Most wires are nowhere near, and their two ends are enough to tell. A wire sags less than a tenth.
                Vector3 start = view.WorldToScreenPoint(from), end = view.WorldToScreenPoint(to);
                if (GetDistance(cursor, start, end) > best + Vector2.Distance(start, end) * 0.1f) continue;

                Vector3 last = Vector3.zero;
                for (int i = 0; i <= steps; i++)
                {
                    Vector3 point = view.WorldToScreenPoint(Wire.GetPoint(from, to, Mathf.Lerp(0.08f, 0.92f, i / (float)steps)));
                    if (i > 0 && last.z > 0f && point.z > 0f && GetDistance(cursor, last, point) < best)
                    {
                        best = GetDistance(cursor, last, point);
                        pointed = wire;
                    }
                    last = point;
                }
            }
        return pointed != null;

        static float GetDistance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 line = b - a;
            float t = line.sqrMagnitude < 0.001f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, line) / line.sqrMagnitude);
            return Vector2.Distance(point, a + line * t);
        }
    }

    public void StopWiring()
    {
        IsWiring = wireChained = pressPickedStart = pressedInWorld = false;
        wireStart = justWired = null;
        shownWiring = null;
        foundReachable = null;
        reachable.Clear();
        wireNodes.Clear();
        wireLights.Clear();
        if (PP) PP.Hide();
    }
}
