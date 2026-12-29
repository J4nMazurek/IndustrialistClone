using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class World
{
    public SparseInfiniteGrid<int> Buildings { get; } = new(0);
    public Dictionary<int, Build> BuildInstances { get; } = new();

    public Dictionary<int, Pipe> Pipes { get; } = new();     // their cells are in Buildings too

    public Dictionary<int, Wire> Wires { get; } = new();
    public Weather Weather { get; } = new();   // and the time of day

    private readonly List<PipeNetwork> networks = new();
    private bool networksChanged;
    private readonly List<PowerGrid> grids = new();
    private bool wiresChanged;

    // Goes up whenever something is placed, removed, joined or wired, so others know when to look again
    public int Revision { get; private set; }

    private int nextInstanceID = 1;   // 0 means empty

    // Hands out power, runs the machines and moves resources through the pipes
    public void Tick(float deltaTime)
    {
        if (networksChanged) RebuildNetworks();
        if (wiresChanged) RebuildGrids();
        Weather.Tick(deltaTime);
        foreach (PowerGrid grid in grids) grid.Tick(deltaTime);
        foreach (Build build in BuildInstances.Values) build.Tick(deltaTime, Weather);
        foreach (PipeNetwork network in networks) network.Tick(deltaTime);
    }

    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Vector2Int size = definition.GetSize(rotation);

        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
                if (Buildings[position.x + x, position.y + y] != 0)
                    return false;

        return true;
    }

    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        build = null;

        if (!CanPlace(definition, rotation, position))
            return false;

        build = new Build(nextInstanceID++, definition, position, rotation);
        BuildInstances.Add(build.InstanceID, build);
        SetCells(build, build.InstanceID);
        networksChanged = true;
        Revision++;
        return true;
    }

    public bool Remove(int instanceID)
    {
        if (!BuildInstances.Remove(instanceID, out Build build))
            return false;

        while (build.Wires.Count > 0) RemoveWire(build.Wires[0].InstanceID);
        SetCells(build, 0);
        networksChanged = true;
        Revision++;
        return true;
    }

    // Puts back something that was removed, with everything that was in it. False if the place is taken by now.
    public bool Restore(Build build)
    {
        if (BuildInstances.ContainsKey(build.InstanceID) ||
            !CanPlace(build.Definition, build.Rotation, build.Position)) return false;

        BuildInstances.Add(build.InstanceID, build);
        SetCells(build, build.InstanceID);
        networksChanged = wiresChanged = true;
        Revision++;
        return true;
    }

    // Both of its buildings have to be there
    public bool Restore(Wire wire)
    {
        if (!BuildInstances.ContainsKey(wire.A.InstanceID) || !BuildInstances.ContainsKey(wire.B.InstanceID) ||
            !Wires.TryAdd(wire.InstanceID, wire)) return false;

        wire.Flow = 0f;
        wire.A.Wires.Add(wire);
        wire.B.Wires.Add(wire);
        wiresChanged = true;
        Revision++;
        return true;
    }

    // It still knows its old network, so RebuildNetworks gives it back its share of what was inside
    public bool Restore(Pipe pipe)
    {
        if (!IsFree(pipe.Position)) return false;

        Pipes.Add(pipe.InstanceID, pipe);
        Buildings[pipe.Position.x, pipe.Position.y] = pipe.InstanceID;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (pipe.Connections.Has(side) && TryGetPipe(pipe.Position + side.Offset(), out Pipe next))
                next.Connections |= side.Opposite();
        networksChanged = true;
        Revision++;
        return true;
    }

    // Changes a pipe that is there already. The pipes it is joined to have to be changed along with it.
    public void SetPipe(Pipe pipe, PlannedPipe state)
    {
        pipe.Definition = state.Definition;
        pipe.Connections = state.Connections;
        networksChanged = true;
        Revision++;
    }

    // Finds which wire points a wire between two buildings would hang on, or why there can't be one.
    // Of the ones that fit it takes the pair with the shortest wire.
    public WireProblem CheckWire(Build a, Build b, out Voltage atA, out Voltage atB)
    {
        atA = atB = Voltage.Low;
        PowerDefinition powerA = a.Definition.Power, powerB = b.Definition.Power;
        if (powerA.Points.Length == 0 || powerB.Points.Length == 0) return WireProblem.NoWires;
        if (a == b) return WireProblem.SameBuilding;
        foreach (Wire wire in a.Wires)
            if (wire.GetOther(a) == b) return WireProblem.AlreadyConnected;

        // The highest voltage first, so two Substations side by side use their high ends
        float shortest = float.MaxValue;
        for (Voltage endA = Voltage.High; endA >= Voltage.Low; endA--)
            for (Voltage endB = Voltage.High; endB >= Voltage.Low; endB--)
            {
                if (!PowerDefinition.Fits(endA, endB) || !powerA.Has(endA) || !powerB.Has(endB)) continue;
                float length = Wire.GetDistance(a.GetWireCenter(endA), b.GetWireCenter(endB));
                if (length >= shortest - 0.01f) continue;
                shortest = length;
                atA = endA;
                atB = endB;
            }

        if (shortest == float.MaxValue) return WireProblem.WrongVoltage;
        // A little extra, so a wire of exactly the maximum length also fits after its buildings are pasted or turned
        return shortest > GetReach(powerA, powerB) + 0.01f ? WireProblem.TooFar : WireProblem.None;
    }

    // Whichever of the two reaches further
    public static float GetReach(PowerDefinition a, PowerDefinition b) => Mathf.Max(a.Range, b.Range);

    public bool TryConnect(Build a, Build b, out Wire wire)
    {
        wire = null;
        if (CheckWire(a, b, out Voltage atA, out Voltage atB) != WireProblem.None) return false;

        wire = new Wire(nextInstanceID++, a, b, atA, atB);
        Wires.Add(wire.InstanceID, wire);
        a.Wires.Add(wire);
        b.Wires.Add(wire);
        wiresChanged = true;
        Revision++;
        return true;
    }

    public bool RemoveWire(int instanceID)
    {
        if (!Wires.Remove(instanceID, out Wire wire))
            return false;

        wire.A.Wires.Remove(wire);
        wire.B.Wires.Remove(wire);
        wiresChanged = true;
        Revision++;
        return true;
    }

    public bool IsFree(Vector2Int cell) => Buildings[cell.x, cell.y] == 0;

    public bool TryGetBuild(Vector2Int cell, out Build build) =>
        BuildInstances.TryGetValue(Buildings[cell.x, cell.y], out build);

    public bool TryGetPipe(Vector2Int cell, out Pipe pipe) =>
        Pipes.TryGetValue(Buildings[cell.x, cell.y], out pipe);

    // Sides of a cell where a machine has a port of this kind facing it
    public PipeSides GetPortSides(Vector2Int cell, ResourceKind kind)
    {
        PipeSides sides = PipeSides.None;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (TryGetPort(cell, side, out NodeDefinition node, kind)) sides |= side;
        return sides;
    }

    // The sides of a pipe where it is joined to a thinner one: a higher tier. The plan is for pipes that aren't placed yet.
    public PipeSides GetThinnerSides(Vector2Int cell, PipeDefinition definition, PipeSides connections,
        Dictionary<Vector2Int, PlannedPipe> plan = null)
    {
        PipeSides sides = PipeSides.None;
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!connections.Has(side)) continue;
            Vector2Int next = cell + side.Offset();
            PipeDefinition other = plan != null && plan.TryGetValue(next, out PlannedPipe planned) ? planned.Definition
                : TryGetPipe(next, out Pipe pipe) ? pipe.Definition : null;
            if (other != null && other.Tier > definition.Tier) sides |= side;
        }
        return sides;
    }

    public bool IsInFrontOfPort(Vector2Int cell) =>
        GetPortSides(cell, ResourceKind.Item) != PipeSides.None ||
        GetPortSides(cell, ResourceKind.Fluid) != PipeSides.None;

    public bool TryGetPort(Vector2Int cell, PipeSides side, out NodeDefinition node, ResourceKind kind)
    {
        node = null;
        Vector2Int behind = cell + side.Offset();
        if (!TryGetBuild(behind, out Build build)) return false;

        for (int i = 0; i < build.Nodes.Length; i++)
        {
            if (build.Definition.Nodes[i].Kind != kind ||
                build.GetPipeCell(i) != cell || build.GetNodeCell(i) != behind) continue;
            node = build.Definition.Nodes[i];
            return true;
        }
        return false;
    }

    // What a pipe in this cell has to carry because of the pipe or port that is there. Null = anything.
    public ResourceKind? GetPipeKind(Vector2Int cell, ResourceKind preferred)
    {
        if (TryGetPipe(cell, out Pipe pipe)) return pipe.Kind;
        if (GetPortSides(cell, preferred) != PipeSides.None) return preferred;

        ResourceKind other = preferred == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item;
        return GetPortSides(cell, other) != PipeSides.None ? other : null;
    }

    // The direction that carries on straight from the only thing connected here, or None
    public PipeSides GetStraightExit(Vector2Int cell, ResourceKind kind)
    {
        PipeSides sides = GetPortSides(cell, kind);
        if (TryGetPipe(cell, out Pipe pipe)) sides |= pipe.Connections;
        return sides.Count() == 1 ? sides.Opposite() : PipeSides.None;
    }

    // An empty cell no line can lead out of: every neighbour is taken, and none is a pipe to upgrade
    public bool IsBoxedIn(Vector2Int cell, PipeDefinition definition)
    {
        if (!IsFree(cell)) return false;
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (IsFree(next) || (TryGetPipe(next, out Pipe pipe) && pipe.CanUpgradeTo(definition))) return false;
        }
        return true;
    }

    // Works out what happens to every cell a line touches, including pipes that are already there.
    // The line upgrades pipes of a lower tier that it runs over. Better ones keep their tier.
    // False if the line can't be placed or wouldn't change anything.
    public bool PlanPipes(IReadOnlyList<Vector2Int> path, PipeDefinition definition,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        plan.Clear();
        bool changes = false;

        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int cell = path[i];
            if (!plan.ContainsKey(cell))
            {
                if (TryGetPipe(cell, out Pipe pipe))
                {
                    if (pipe.Kind != definition.Kind) return false;
                    bool upgrade = pipe.CanUpgradeTo(definition);
                    plan[cell] = new PlannedPipe(upgrade ? definition : pipe.Definition, pipe.Connections);
                    if (upgrade) changes = true;
                }
                else if (IsFree(cell))
                {
                    plan[cell] = new PlannedPipe(definition, PipeSides.None);
                    changes = true;
                }
                else return false;
            }

            if (i == 0) continue;
            PipeSides side = path[i - 1].Towards(cell);
            if (side == PipeSides.None) return false;
            if (!plan[path[i - 1]].Connections.Has(side)) changes = true;
            plan[path[i - 1]] = plan[path[i - 1]].With(side);
            plan[cell] = plan[cell].With(side.Opposite());
        }

        if (!changes) return false;
        // What the ends point at, before anything else joins them
        PipeSides start = GetExit(path[0], definition.Kind, plan), end = GetExit(path[path.Count - 1], definition.Kind, plan);
        foreach (Vector2Int cell in path) JoinLooseEnds(cell, definition.Kind, plan);
        JoinAhead(path[0], start, definition.Kind, plan);
        JoinAhead(path[path.Count - 1], end, definition.Kind, plan);
        return true;
    }

    // Joins a new pipe to every pipe whose open end faces it, so it doesn't matter which of the two came first.
    // Pipes that only pass by stay separate.
    private void JoinLooseEnds(Vector2Int cell, ResourceKind kind, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        if (!IsFree(cell)) return;   // already a pipe, so it was joined on purpose

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (plan.ContainsKey(next) || !TryGetPipe(next, out Pipe pipe) || pipe.Kind != kind) continue;

            bool alone = pipe.Connections == PipeSides.None && GetPortSides(next, kind) == PipeSides.None;
            if (!alone && GetStraightExit(next, kind) != side.Opposite()) continue;
            plan[cell] = plan[cell].With(side);
            plan[next] = new PlannedPipe(pipe.Definition, pipe.Connections | side.Opposite());
        }
    }

    // The sides where an end of a line looks for a pipe: straight on. All of them if it is a single pipe on its own.
    private PipeSides GetExit(Vector2Int cell, ResourceKind kind, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        if (!IsFree(cell)) return PipeSides.None;
        PipeSides sides = plan[cell].Connections | GetPortSides(cell, kind);
        return sides == PipeSides.None ? PipeSides.All : sides.Count() == 1 ? sides.Opposite() : PipeSides.None;
    }

    // Joins an end of a line to the pipe it runs straight into. That can be the line's own start,
    // which is how a square closes when it stops one cell early.
    private void JoinAhead(Vector2Int cell, PipeSides exit, ResourceKind kind, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!exit.Has(side)) continue;
            Vector2Int ahead = cell + side.Offset();
            if (!plan.TryGetValue(ahead, out PlannedPipe other))
            {
                if (!TryGetPipe(ahead, out Pipe pipe) || pipe.Kind != kind) continue;
                other = new PlannedPipe(pipe.Definition, pipe.Connections);
            }
            plan[cell] = plan[cell].With(side);
            plan[ahead] = other.With(side.Opposite());
        }
    }

    // Applies a plan from PlanPipes
    public void PlacePipes(Dictionary<Vector2Int, PlannedPipe> plan)
    {
        foreach ((Vector2Int cell, PlannedPipe planned) in plan)
        {
            if (!TryGetPipe(cell, out Pipe pipe))
            {
                pipe = new Pipe(nextInstanceID++, planned.Definition, cell);
                Pipes.Add(pipe.InstanceID, pipe);
                Buildings[cell.x, cell.y] = pipe.InstanceID;
            }
            pipe.Definition = planned.Definition;
            pipe.Connections = planned.Connections;
        }
        networksChanged = true;
        Revision++;
    }

    public bool RemovePipe(int instanceID)
    {
        if (!Pipes.Remove(instanceID, out Pipe pipe))
            return false;

        Buildings[pipe.Position.x, pipe.Position.y] = 0;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (pipe.Connections.Has(side) && TryGetPipe(pipe.Position + side.Offset(), out Pipe next))
                next.Connections &= ~side.Opposite();
        networksChanged = true;
        Revision++;
        return true;
    }

    // Groups the pipes that are joined. What was inside stays with the pipes it was in, so cutting a line
    // splits its contents, and removing a pipe loses what that piece held.
    private void RebuildNetworks()
    {
        networksChanged = false;
        networks.Clear();
        HashSet<Pipe> done = new();
        List<Pipe> open = new();
        Dictionary<PipeNetwork, int> previous = new();   // old networks, and how many of their pipes are in this one

        foreach (Pipe first in Pipes.Values)
        {
            if (!done.Add(first)) continue;
            PipeNetwork network = new(first.Kind);
            previous.Clear();
            open.Add(first);

            while (open.Count > 0)
            {
                Pipe pipe = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                if (pipe.Network != null)
                    previous[pipe.Network] = previous.GetValueOrDefault(pipe.Network) + 1;
                pipe.Network = network;
                network.Add(pipe);

                foreach (PipeSides side in PipeSidesExtensions.Each)
                    if (pipe.Connections.Has(side) && TryGetPipe(pipe.Position + side.Offset(), out Pipe next) &&
                        next.Kind == pipe.Kind && done.Add(next)) open.Add(next);
            }

            foreach ((PipeNetwork old, int pipes) in previous) network.TakeOver(old, pipes);
            networks.Add(network);
        }

        foreach (Build build in BuildInstances.Values)
            for (int i = 0; i < build.Nodes.Length; i++)
                if (TryGetPipe(build.GetPipeCell(i), out Pipe pipe) && pipe.Kind == build.Definition.Nodes[i].Kind)
                    pipe.Network.AddPort(build, i);
    }

    // Groups the buildings that are joined by wires. What they hold is stored in the buildings themselves.
    private void RebuildGrids()
    {
        wiresChanged = false;
        grids.Clear();
        HashSet<Build> done = new();

        foreach (Build first in BuildInstances.Values)
        {
            if (first.Wires.Count == 0)
            {
                first.LosePower();
                first.HasSource = first.IsFull = false;
                first.PowerFlow = first.PowerPassed = 0f;
                first.BlockedBy = null;
                continue;
            }
            if (!done.Add(first)) continue;

            List<Build> joined = new() { first };
            for (int i = 0; i < joined.Count; i++)
                foreach (Wire wire in joined[i].Wires)
                    if (done.Add(wire.GetOther(joined[i]))) joined.Add(wire.GetOther(joined[i]));
            grids.Add(new PowerGrid(joined));
        }
    }

    private void SetCells(Build build, int value)
    {
        for (int x = 0; x < build.Size.x; x++)
            for (int y = 0; y < build.Size.y; y++)
                Buildings[build.Position.x + x, build.Position.y + y] = value;
    }
}