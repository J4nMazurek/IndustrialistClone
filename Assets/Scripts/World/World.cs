using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class World
{
    public SparseInfiniteGrid<int> Buildings { get; } = new(0);
    public Dictionary<int, Build> BuildInstances { get; } = new();

    public Dictionary<int, Pipe> Pipes { get; } = new();     // their cells are in Buildings too

    private readonly List<PipeNetwork> networks = new();
    private bool networksChanged;

    private int nextInstanceID = 1;   // 0 means empty

    // Runs the machines and moves resources through the pipes
    public void Tick(float deltaTime)
    {
        if (networksChanged) RebuildNetworks();
        foreach (Build build in BuildInstances.Values) build.Tick(deltaTime);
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
        return true;
    }

    public bool Remove(int instanceID)
    {
        if (!BuildInstances.Remove(instanceID, out Build build))
            return false;

        SetCells(build, 0);
        networksChanged = true;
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
        JoinLooseEnds(path[0], definition.Kind, plan);
        JoinLooseEnds(path[path.Count - 1], definition.Kind, plan);
        return true;
    }

    // Joins an end of a line to a pipe whose open end faces it, and to the pipe it runs straight into.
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

        // The other way round: this end points straight at a pipe. That can be the line's own start,
        // which is how a square closes when it stops one cell early.
        PipeSides sides = plan[cell].Connections | GetPortSides(cell, kind);
        if (sides.Count() != 1) return;

        PipeSides exit = sides.Opposite();
        Vector2Int ahead = cell + exit.Offset();
        if (!plan.TryGetValue(ahead, out PlannedPipe other))
        {
            if (!TryGetPipe(ahead, out Pipe pipe) || pipe.Kind != kind) return;
            other = new PlannedPipe(pipe.Definition, pipe.Connections);
        }
        plan[cell] = plan[cell].With(exit);
        plan[ahead] = other.With(exit.Opposite());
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

    private void SetCells(Build build, int value)
    {
        for (int x = 0; x < build.Size.x; x++)
            for (int y = 0; y < build.Size.y; y++)
                Buildings[build.Position.x + x, build.Position.y + y] = value;
    }
}