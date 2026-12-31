using UnityEngine;

// The same fixture exists for item and fluid pipes and for every tier. This finds the one that fits what is around it:
// a fixture has the highest tier of the pipes that are joined to it.
public static class FixtureVersions
{
    // The closest one if there is none for exactly this pipe. The kind matters more than the tier.
    public static BuildDefinition Find(BuildDefinition fixture, ResourceKind kind, int tier)
    {
        BuildDefinition best = fixture;
        int bestScore = GetScore(fixture, kind, tier);
        foreach (BuildDefinition version in fixture.Fixture.Family)
        {
            int score = GetScore(version, kind, tier);
            if (score <= bestScore) continue;
            best = version;
            bestScore = score;
        }
        return best;
    }

    private static int GetScore(BuildDefinition version, ResourceKind kind, int tier) =>
        (version.Fixture.Pipe.Kind == kind ? 2 : 0) + (version.Fixture.Pipe.Tier == tier ? 1 : 0);

    // What a placed one should be. The same one if it fits already, and never a lower tier.
    public static BuildDefinition Fit(World world, Build build)
    {
        PipeDefinition pipe = build.Definition.Fixture.Pipe;
        if (!IsJoined(world, build) && TryGetOtherPipe(world, build, out Pipe other))
            return Find(build.Definition, other.Kind, Mathf.Max(pipe.Tier, other.Definition.Tier));
        return Fit(world, build.Definition, build.Rotation, build.Position);
    }

    public static BuildDefinition Fit(World world, BuildDefinition fixture, int rotation, Vector2Int cell,
        FixturePlan plan = null)
    {
        PipeDefinition own = fixture.Fixture.Pipe;
        int tier = own.Tier;
        foreach (NodeDefinition node in fixture.Nodes)
            tier = Mathf.Max(tier, GetJoinedTier(world, own.Kind, cell, GetSide(node, rotation), plan));
        return tier > own.Tier ? Find(fixture, own.Kind, tier) : fixture;
    }

    // Of the pipe on this side, also if that is inside another fixture or a junction. 0 = none.
    private static int GetJoinedTier(World world, ResourceKind kind, Vector2Int cell, PipeSides side, FixturePlan plan)
    {
        Vector2Int next = cell + side.Offset();
        if (plan != null && plan.TryGet(next, side.Opposite(), out PipeDefinition planned))
            return planned.Kind == kind ? planned.Tier : 0;
        return world.TryGetPipe(next, side, out Pipe pipe) && pipe.Kind == kind ? pipe.Definition.Tier : 0;
    }

    // The ports with nothing in front of them, as bits: 1 for the first port, 2 for the second, 4 for the third...
    public static int GetOpenPorts(World world, BuildDefinition fixture, int rotation, Vector2Int cell,
        FixturePlan plan = null)
    {
        int open = 0;
        ResourceKind kind = fixture.Fixture.Pipe.Kind;
        for (int i = 0; i < fixture.Nodes.Length; i++)
        {
            PipeSides side = GetSide(fixture.Nodes[i], rotation);
            bool isUsed = GetJoinedTier(world, kind, cell, side, plan) > 0 || world.TryGetPort(cell, side, out _, kind);
            if (!isUsed) open |= 1 << i;
        }
        return open;
    }

    public static PipeSides GetSide(NodeDefinition node, int rotation) =>
        Vector2Int.zero.Towards(node.PipeCell).Rotate(rotation);

    // ---- One that isn't joined to anything can also change between items and fluids ----

    public static bool CanBecome(World world, Build build, ResourceKind kind) =>
        !IsJoined(world, build) && Find(build.Definition, kind, 1).Fixture.Pipe.Kind == kind;

    private static bool IsJoined(World world, Build build) =>
        GetOpenPorts(world, build.Definition, build.Rotation, build.Position) != (1 << build.Nodes.Length) - 1;

    // A pipe of the other kind that ends right in front of a port
    private static bool TryGetOtherPipe(World world, Build build, out Pipe pipe)
    {
        foreach (NodeDefinition node in build.Definition.Nodes)
        {
            PipeSides side = GetSide(node, build.Rotation);
            Vector2Int next = build.Position + side.Offset();
            if (!world.TryGetPipe(next, out pipe) || !CanBecome(world, build, pipe.Kind)) continue;

            bool isAlone = pipe.Connections == PipeSides.None && world.GetPortSides(next, pipe.Kind) == PipeSides.None;
            if (isAlone || world.GetStraightExit(next, pipe.Kind) == side.Opposite()) return true;
        }
        pipe = null;
        return false;
    }
}
