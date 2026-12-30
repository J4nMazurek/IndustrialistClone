using System.Collections.Generic;
using UnityEngine;

// What is around a cell that matters to a pipe: machine ports, other pipes and room to carry on.
// These read like functions of World: world.GetPortSides(cell, kind).
public static class PipeSurroundings
{
    // Sides of a cell where a machine has a port of this kind facing it
    public static PipeSides GetPortSides(this World world, Vector2Int cell, ResourceKind kind)
    {
        PipeSides sides = PipeSides.None;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (world.TryGetPort(cell, side, out _, kind)) sides |= side;
        return sides;
    }

    public static bool IsInFrontOfPort(this World world, Vector2Int cell) =>
        world.GetPortSides(cell, ResourceKind.Item) != PipeSides.None ||
        world.GetPortSides(cell, ResourceKind.Fluid) != PipeSides.None;

    // The port of the machine on one side of a cell, if it has one of this kind that faces the cell
    public static bool TryGetPort(this World world, Vector2Int cell, PipeSides side, out NodeDefinition node,
        ResourceKind kind)
    {
        node = null;
        Vector2Int behind = cell + side.Offset();
        if (!world.TryGetBuild(behind, out Build build)) return false;

        for (int i = 0; i < build.Nodes.Length; i++)
        {
            // Both cells have to fit, because a cell at a corner can have ports on two sides
            if (build.GetPipeCell(i) != cell || build.GetNodeCell(i) != behind) continue;
            if (build.Definition.Nodes[i].Kind != kind) continue;

            node = build.Definition.Nodes[i];
            return true;
        }
        return false;
    }

    // The sides of a pipe where it is joined to a thinner one: a higher tier.
    // The plan is for pipes that aren't placed yet.
    public static PipeSides GetThinnerSides(this World world, Vector2Int cell, PipeDefinition definition,
        PipeSides connections, Dictionary<Vector2Int, PlannedPipe> plan = null)
    {
        PipeSides sides = PipeSides.None;
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!connections.Has(side)) continue;
            PipeDefinition other = GetDefinition(world, cell + side.Offset(), plan);
            if (other != null && other.Tier > definition.Tier) sides |= side;
        }
        return sides;
    }

    // The pipe that is or is going to be in a cell, or null
    private static PipeDefinition GetDefinition(World world, Vector2Int cell, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        if (plan != null && plan.TryGetValue(cell, out PlannedPipe planned)) return planned.Definition;
        return world.TryGetPipe(cell, out Pipe pipe) ? pipe.Definition : null;
    }

    // What a pipe in this cell has to carry because of the pipe or port that is there. Null = anything.
    // If there are ports for both, it takes the preferred one.
    public static ResourceKind? GetPipeKind(this World world, Vector2Int cell, ResourceKind preferred)
    {
        if (world.TryGetPipe(cell, out Pipe pipe)) return pipe.Kind;
        if (world.GetPortSides(cell, preferred) != PipeSides.None) return preferred;

        ResourceKind other = preferred == ResourceKind.Item ? ResourceKind.Fluid : ResourceKind.Item;
        return world.GetPortSides(cell, other) != PipeSides.None ? other : null;
    }

    // The direction that carries on straight from the only thing connected here, or None
    public static PipeSides GetStraightExit(this World world, Vector2Int cell, ResourceKind kind)
    {
        PipeSides sides = world.GetPortSides(cell, kind);
        if (world.TryGetPipe(cell, out Pipe pipe)) sides |= pipe.Connections;
        return sides.Count() == 1 ? sides.Opposite() : PipeSides.None;
    }

    // An empty cell no line can lead out of: every neighbour is taken, and none is a pipe to upgrade
    public static bool IsBoxedIn(this World world, Vector2Int cell, PipeDefinition definition)
    {
        if (!world.IsFree(cell)) return false;

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (world.IsFree(next)) return false;
            if (world.TryGetPipe(next, out Pipe pipe) && pipe.CanUpgradeTo(definition)) return false;
        }
        return true;
    }
}
