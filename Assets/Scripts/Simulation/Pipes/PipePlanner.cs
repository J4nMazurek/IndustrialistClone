using System.Collections.Generic;
using UnityEngine;

// Works out how a new line of pipes joins up with itself and with what is there already.
// The preview and the placement both use the same plan, so they always match.
public static class PipePlanner
{
    // Works out what happens to every cell a line touches, including pipes that are already there.
    // The line upgrades pipes of a lower tier that it runs over. Better ones keep their tier.
    // False if the line can't be placed or wouldn't change anything.
    public static bool TryPlan(World world, IReadOnlyList<Vector2Int> path, PipeDefinition definition,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        plan.Clear();
        if (!TryPlanLine(world, path, definition, plan)) return false;

        // What the ends point at, before anything else joins them
        ResourceKind kind = definition.Kind;
        Vector2Int first = path[0];
        Vector2Int last = path[path.Count - 1];
        PipeSides firstExit = GetExit(world, first, kind, plan);
        PipeSides lastExit = GetExit(world, last, kind, plan);

        foreach (Vector2Int cell in path) JoinLooseEnds(world, cell, kind, plan);
        JoinAhead(world, first, firstExit, kind, plan);
        JoinAhead(world, last, lastExit, kind, plan);
        return true;
    }

    // The line on its own, every cell joined to the one before. A line can go through the same cell twice.
    private static bool TryPlanLine(World world, IReadOnlyList<Vector2Int> path, PipeDefinition definition,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        bool hasChanges = false;
        for (int i = 0; i < path.Count; i++)
        {
            if (!TryPlanCell(world, path[i], definition, plan, ref hasChanges)) return false;
            if (i == 0 || IsThroughJunction(world, path[i - 1], path[i], definition.Kind)) continue;
            if (!TryJoin(path[i - 1], path[i], plan, ref hasChanges)) return false;
        }
        return hasChanges;
    }

    // Then the line goes on at the other side, and the junction joins the two by itself
    private static bool IsThroughJunction(World world, Vector2Int from, Vector2Int to, ResourceKind kind)
    {
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (world.TryCrossJunction(from, side, kind, out Vector2Int exit) && exit == to) return true;
        return false;
    }

    // False if something else is in the way
    private static bool TryPlanCell(World world, Vector2Int cell, PipeDefinition definition,
        Dictionary<Vector2Int, PlannedPipe> plan, ref bool hasChanges)
    {
        if (plan.ContainsKey(cell)) return true;

        if (world.IsFree(cell))
        {
            plan[cell] = new PlannedPipe(definition, PipeSides.None);
            hasChanges = true;
            return true;
        }

        if (!world.TryGetPipe(cell, out Pipe pipe) || pipe.Kind != definition.Kind) return false;

        bool isUpgrade = pipe.CanUpgradeTo(definition);
        plan[cell] = new PlannedPipe(isUpgrade ? definition : pipe.Definition, pipe.Connections);
        if (isUpgrade) hasChanges = true;
        return true;
    }

    // False if the cells aren't next to each other
    private static bool TryJoin(Vector2Int from, Vector2Int to, Dictionary<Vector2Int, PlannedPipe> plan,
        ref bool hasChanges)
    {
        PipeSides side = from.Towards(to);
        if (side == PipeSides.None) return false;

        if (!plan[from].Connections.Has(side)) hasChanges = true;
        plan[from] = plan[from].With(side);
        plan[to] = plan[to].With(side.Opposite());
        return true;
    }

    // The sides where an end of a line looks for a pipe: straight on. All of them if it is a single pipe on its own.
    private static PipeSides GetExit(World world, Vector2Int cell, ResourceKind kind,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        if (!world.IsFree(cell)) return PipeSides.None;

        PipeSides sides = plan[cell].Connections | world.GetPortSides(cell, kind);
        if (sides == PipeSides.None) return PipeSides.All;
        return sides.Count() == 1 ? sides.Opposite() : PipeSides.None;
    }

    // Joins a new pipe to every pipe whose open end faces it, so it doesn't matter which of the two came first.
    // Pipes that only pass by stay separate.
    private static void JoinLooseEnds(World world, Vector2Int cell, ResourceKind kind,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        if (!world.IsFree(cell)) return;   // already a pipe, so it was joined on purpose

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (plan.ContainsKey(next) || !world.TryGetPipe(next, out Pipe pipe) || pipe.Kind != kind) continue;

            bool isAlone = pipe.Connections == PipeSides.None && world.GetPortSides(next, kind) == PipeSides.None;
            if (!isAlone && world.GetStraightExit(next, kind) != side.Opposite()) continue;

            plan[cell] = plan[cell].With(side);
            plan[next] = new PlannedPipe(pipe.Definition, pipe.Connections | side.Opposite());
        }
    }

    // Joins an end of a line to the pipe it runs straight into. That can be the line's own start,
    // which is how a square closes when it stops one cell early.
    private static void JoinAhead(World world, Vector2Int cell, PipeSides exit, ResourceKind kind,
        Dictionary<Vector2Int, PlannedPipe> plan)
    {
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!exit.Has(side)) continue;

            Vector2Int ahead = cell + side.Offset();
            if (!plan.TryGetValue(ahead, out PlannedPipe other))
            {
                if (!world.TryGetPipe(ahead, out Pipe pipe) || pipe.Kind != kind) continue;
                other = new PlannedPipe(pipe.Definition, pipe.Connections);
            }
            plan[cell] = plan[cell].With(side);
            plan[ahead] = other.With(side.Opposite());
        }
    }
}
