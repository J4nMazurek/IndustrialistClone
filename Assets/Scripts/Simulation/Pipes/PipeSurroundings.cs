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

    // The port of another machine right against this one, if things can go from one to the other.
    // Not for junctions and fixtures, because those have pipes.
    public static bool TryGetTouchingPort(this World world, NodeDefinition node, Vector2Int nodeCell,
        Vector2Int pipeCell, out Build other, out int otherNode)
    {
        otherNode = -1;
        if (!world.TryGetBuild(pipeCell, out other) || other.InnerPipes != null) return false;

        for (int i = 0; i < other.Nodes.Length; i++)
        {
            // They have to face each other, so each one's pipe cell is the cell behind the other
            if (other.GetPipeCell(i) != nodeCell || other.GetNodeCell(i) != pipeCell) continue;

            NodeDefinition facing = other.Definition.Nodes[i];
            bool isPair = (node.Direction, facing.Direction) is
                (NodeDirection.Output, NodeDirection.Input) or (NodeDirection.Input, NodeDirection.Output);
            if (facing.Kind != node.Kind || !isPair) continue;

            otherNode = i;
            return true;
        }
        return false;
    }

    // Where a line that goes straight into a junction or fixture comes out again. False if there is none that it fits.
    public static bool TryCrossJunction(this World world, Vector2Int cell, PipeSides direction, ResourceKind kind,
        out Vector2Int exit)
    {
        exit = cell + direction.Offset();
        bool hasCrossed = false;
        while (world.TryGetPipe(exit, direction, out Pipe pipe) && pipe.IsInBuild && pipe.Kind == kind &&
            world.TryGetPipe(exit, direction.Opposite(), out _))   // it also has to go on at the other side
        {
            exit += direction.Offset();
            hasCrossed = true;
        }
        return hasCrossed;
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

    // The model for a pipe in this cell. A fixture looks like another pipe to it, so the line goes on without a plate.
    // The plan is for pipes that aren't placed yet, and so are the extra ports.
    public static PipePiece GetPiece(this World world, Vector2Int cell, PipeDefinition definition, PipeSides connections,
        Dictionary<Vector2Int, PlannedPipe> plan = null, PipeSides extraPorts = PipeSides.None)
    {
        PipeSides fixtures = PipeSides.None;
        PipeSides thinner = world.GetThinnerSides(cell, definition, connections, plan);
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!world.TryGetBuild(cell + side.Offset(), out Build build) || build.Fixture == null) continue;
            if (!world.TryGetPipe(build.Position, side, out Pipe end) || end.Kind != definition.Kind) continue;
            fixtures |= side;
            if (end.Definition.Tier > definition.Tier) thinner |= side;
        }
        PipeSides ports = extraPorts | (world.GetPortSides(cell, definition.Kind) & ~fixtures);
        return definition.GetPiece(connections | fixtures, ports, thinner);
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
        return world.HasFixedPort(cell, other, preferred) ? other : null;
    }

    // Ports of this kind, but not of loose fixtures that can change to the preferred one
    private static bool HasFixedPort(this World world, Vector2Int cell, ResourceKind kind, ResourceKind preferred)
    {
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (!world.TryGetPort(cell, side, out _, kind)) continue;
            world.TryGetBuild(cell + side.Offset(), out Build build);
            if (build.Fixture == null || !FixtureVersions.CanBecome(world, build, preferred)) return true;
        }
        return false;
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
