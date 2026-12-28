using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class World
{
    public SparseInfiniteGrid<int> Buildings { get; } = new(0);
    public Dictionary<int, Build> BuildInstances { get; } = new();

    public Dictionary<int, Pipe> Pipes { get; } = new();     // their cells are in Buildings too

    private int nextInstanceID = 1;   // 0 means empty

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
        return true;
    }

    public bool Remove(int instanceID)
    {
        if (!BuildInstances.Remove(instanceID, out Build build))
            return false;

        SetCells(build, 0);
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

    // Works out the connections of every cell a line touches, including pipes that are already there.
    // False if the line can't be placed or wouldn't change anything.
    public bool PlanPipes(IReadOnlyList<Vector2Int> path, ResourceKind kind, Dictionary<Vector2Int, PipeSides> plan)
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
                    if (pipe.Kind != kind) return false;
                    plan[cell] = pipe.Connections;
                }
                else if (IsFree(cell))
                {
                    plan[cell] = PipeSides.None;
                    changes = true;
                }
                else return false;
            }

            if (i == 0) continue;
            PipeSides side = path[i - 1].Towards(cell);
            if (side == PipeSides.None) return false;
            if (!plan[path[i - 1]].Has(side)) changes = true;
            plan[path[i - 1]] |= side;
            plan[cell] |= side.Opposite();
        }

        if (!changes) return false;
        JoinLooseEnds(path[0], kind, plan);
        JoinLooseEnds(path[path.Count - 1], kind, plan);
        return true;
    }

    // A line that stops right in front of another pipe's open end carries on from it.
    // Pipes that only pass by stay separate.
    private void JoinLooseEnds(Vector2Int cell, ResourceKind kind, Dictionary<Vector2Int, PipeSides> plan)
    {
        if (!IsFree(cell)) return;   // already a pipe, so it was joined on purpose

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (plan.ContainsKey(next) || !TryGetPipe(next, out Pipe pipe) || pipe.Kind != kind) continue;

            bool alone = pipe.Connections == PipeSides.None && GetPortSides(next, kind) == PipeSides.None;
            if (!alone && GetStraightExit(next, kind) != side.Opposite()) continue;
            plan[cell] |= side;
            plan[next] = pipe.Connections | side.Opposite();
        }
    }

    // Applies a plan from PlanPipes. Existing pipes keep their tier.
    public void PlacePipes(PipeDefinition definition, Dictionary<Vector2Int, PipeSides> plan)
    {
        foreach ((Vector2Int cell, PipeSides connections) in plan)
        {
            if (!TryGetPipe(cell, out Pipe pipe))
            {
                pipe = new Pipe(nextInstanceID++, definition, cell);
                Pipes.Add(pipe.InstanceID, pipe);
                Buildings[cell.x, cell.y] = pipe.InstanceID;
            }
            pipe.Connections = connections;
        }
    }

    public bool RemovePipe(int instanceID)
    {
        if (!Pipes.Remove(instanceID, out Pipe pipe))
            return false;

        Buildings[pipe.Position.x, pipe.Position.y] = 0;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (pipe.Connections.Has(side) && TryGetPipe(pipe.Position + side.Offset(), out Pipe next))
                next.Connections &= ~side.Opposite();
        return true;
    }

    private void SetCells(Build build, int value)
    {
        for (int x = 0; x < build.Size.x; x++)
            for (int y = 0; y < build.Size.y; y++)
                Buildings[build.Position.x + x, build.Position.y + y] = value;
    }
}