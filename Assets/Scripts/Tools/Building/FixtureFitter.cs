using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// Makes a pipe fixture fit the spot under the cursor. It takes the version for the pipe that is there, and turns
// it the way things flow: the way the arrows of the x-ray view point. Part of BuildTool.
public class FixtureFitter
{
    private const int RightWay = 10;   // points for a port, see GetScore
    private const int WrongWay = -10;
    private const int MainLine = 1;    // the way in and straight on count a bit more than the sides

    // On ground without a pipe the player picks these, with the same keys as in pipe mode
    public ResourceKind Kind { get; set; } = ResourceKind.Item;
    public int Tier { get; set; } = 1;

    private readonly PipeArrows arrows = new();   // its own, because the ones of the x-ray view stop when it's off
    private World world;
    private int revision = -1;

    [NoAutoStaticsCleanup]
    private static readonly ResourceKind[] Kinds = (ResourceKind[])Enum.GetValues(typeof(ResourceKind));

    // What is around a cell: the sides things come from, the sides they go to, and all sides with a pipe or port
    private struct Flow
    {
        public PipeSides In, Out, Used;
    }

    // The version of the fixture for this spot
    public BuildDefinition GetVersion(World world, BuildDefinition fixture, Vector2Int cell)
    {
        if (world.TryGetPipe(cell, out Pipe pipe)) return Find(fixture, pipe.Kind, pipe.Definition.Tier);

        // What ends here or has a port here
        foreach (ResourceKind kind in Kinds)
        {
            int tier = GetTierAround(world, cell, kind);
            if (tier > 0) return Find(fixture, kind, tier);
        }
        foreach (ResourceKind kind in Kinds)
            if (world.GetPortSides(cell, kind) != PipeSides.None) return Find(fixture, kind, Tier);
        return Find(fixture, Kind, Tier);
    }

    // The highest tier of the pipes that end here, 0 = none
    private static int GetTierAround(World world, Vector2Int cell, ResourceKind kind)
    {
        int tier = 0;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (TryGetLooseEnd(world, cell, side, kind, out Pipe pipe)) tier = Mathf.Max(tier, pipe.Definition.Tier);
        return tier;
    }

    // A pipe on this side that ends here
    private static bool TryGetLooseEnd(World world, Vector2Int cell, PipeSides side, ResourceKind kind, out Pipe pipe)
    {
        Vector2Int next = cell + side.Offset();
        return world.TryGetPipe(next, out pipe) && pipe.Kind == kind && world.GetStraightExit(next, kind) == side.Opposite();
    }

    // The closest one if there is none for exactly this pipe. The kind matters more than the tier.
    private static BuildDefinition Find(BuildDefinition fixture, ResourceKind kind, int tier)
    {
        BuildDefinition best = fixture;
        int bestScore = GetFit(fixture, kind, tier);
        foreach (BuildDefinition version in fixture.Fixture.Versions)
        {
            int score = GetFit(version, kind, tier);
            if (score <= bestScore) continue;
            best = version;
            bestScore = score;
        }
        return best;
    }

    private static int GetFit(BuildDefinition version, ResourceKind kind, int tier) =>
        (version.Fixture.Pipe.Kind == kind ? 2 : 0) + (version.Fixture.Pipe.Tier == tier ? 1 : 0);

    // The rotation that fits the flow best. Stays the same if others are just as good.
    public int GetRotation(World world, BuildDefinition fixture, Vector2Int cell, int rotation)
    {
        Flow flow = GetFlow(world, cell, fixture.Fixture.Pipe.Kind);
        if (flow.Used == PipeSides.None) return rotation;

        int best = rotation;
        int bestScore = int.MinValue;
        for (int turn = 0; turn < 4; turn++)
        {
            int candidate = (rotation + turn) % 4;
            if (!world.CanPlace(fixture, candidate, cell)) continue;
            int score = GetScore(fixture, candidate, flow);
            if (score <= bestScore) continue;
            best = candidate;
            bestScore = score;
        }
        return best;
    }

    // The next one that can be placed here
    public static int GetNextRotation(World world, BuildDefinition fixture, Vector2Int cell, int rotation)
    {
        for (int turn = 1; turn < 4; turn++)
            if (world.CanPlace(fixture, (rotation + turn) % 4, cell)) return (rotation + turn) % 4;
        return (rotation + 1) % 4;
    }

    private static int GetScore(BuildDefinition fixture, int rotation, Flow flow)
    {
        int score = 0;
        for (int i = 0; i < fixture.Nodes.Length; i++)
        {
            NodeDefinition node = fixture.Nodes[i];
            PipeSides side = Vector2Int.zero.Towards(node.PipeCell).Rotate(rotation);
            if (!flow.Used.Has(side)) continue;

            if (i < 2) score += MainLine;
            if (node.Direction == NodeDirection.Through) score += RightWay;
            else if ((node.Direction == NodeDirection.Input ? flow.In : flow.Out).Has(side)) score += RightWay;
            else if ((node.Direction == NodeDirection.Input ? flow.Out : flow.In).Has(side)) score += WrongWay;
        }
        return score;
    }

    private Flow GetFlow(World world, Vector2Int cell, ResourceKind kind)
    {
        if (this.world != world || revision != world.Revision) arrows.Rebuild(world);
        this.world = world;
        revision = world.Revision;

        Flow flow = new();
        world.TryGetPipe(cell, out Pipe here);
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            if (world.TryGetPort(cell, side, out NodeDefinition node, kind))
            {
                flow.Used |= side;
                if (node.Direction == NodeDirection.Output) flow.In |= side;
                else if (node.Direction == NodeDirection.Input) flow.Out |= side;
            }
            else if (here != null && here.Connections.Has(side))
            {
                flow.Used |= side;
                if (!arrows.TryGetCell(here, out PipeCell arrow) || !world.TryGetJoined(here, side, out Pipe next)) continue;
                if (arrow.ArrowsOut.Has(side)) flow.Out |= side;
                else if (arrows.TryGetCell(next, out PipeCell other) && other.ArrowsOut.Has(side.Opposite())) flow.In |= side;
            }
            else if (here == null && TryGetLooseEnd(world, cell, side, kind, out Pipe end))
            {
                flow.Used |= side;
                if (!arrows.TryGetCell(end, out PipeCell arrow)) continue;
                // If its only arrow points away from here, things go away from here too
                if (arrow.ArrowsOut != PipeSides.None || arrow.Ports != arrow.Outputs) flow.Out |= side;
                else if (arrow.HasOutput || arrow.HasArrowIn) flow.In |= side;
            }
        }
        return flow;
    }
}
