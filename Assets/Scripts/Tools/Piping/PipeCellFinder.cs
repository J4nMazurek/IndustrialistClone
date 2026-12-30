using UnityEngine;

// Finds the cell a pipe line would start or end in. On a machine that is the cell in front of the closest port that fits.
public static class PipeCellFinder
{
    // Added to the square distance of a port, so it only wins when there is no better one.
    // An output that leads to an output is worse than a port that already has a pipe.
    private const float TakenPenalty = 1000f;
    private const float SameDirectionPenalty = 10000f;

    // False if a line can't start or end here. The cell is filled in either way.
    public static bool TryFind(World world, PipeDraft draft, Vector3 point, bool isDrawing, float snapDistance,
        out Vector2Int cell)
    {
        cell = GridMath.GetCell(point);
        ResourceKind? kind = draft.GetFixedKind();
        if (!world.TryGetBuild(cell, out Build build))
            return !world.TryGetPipe(cell, out Pipe pipe) || kind == null || pipe.Kind == kind;

        if (!isDrawing && draft.Path.Count == 1 && HasPortAt(build, draft.Path[0]))
        {
            cell = draft.Path[0];   // still on the machine the line starts at
            return true;
        }

        bool isFromOutput = StartsAt(world, draft, NodeDirection.Output);
        bool isFromInput = StartsAt(world, draft, NodeDirection.Input);
        // Passing over a machine while drawing shouldn't pull the line to a port on its far side
        float bestScore = isDrawing ? snapDistance * snapDistance : float.MaxValue;
        bool hasFound = false;
        for (int i = 0; i < build.Nodes.Length; i++)
        {
            NodeDefinition node = build.Definition.Nodes[i];
            if (kind != null && node.Kind != kind) continue;

            Vector2Int port = build.GetPipeCell(i);
            bool isTaken = world.TryGetPipe(port, out Pipe taken);
            if (isTaken ? taken.Kind != node.Kind : !world.IsFree(port)) continue;

            Vector3 offset = GridMath.GetCenter(port) - point;
            float score = offset.x * offset.x + offset.z * offset.z;
            if (!isDrawing)
            {
                if (isTaken) score += TakenPenalty;
                bool isSameDirection = (node.Direction == NodeDirection.Output && isFromOutput) ||
                    (node.Direction == NodeDirection.Input && isFromInput);
                if (isSameDirection) score += SameDirectionPenalty;
            }
            if (score >= bestScore) continue;

            bestScore = score;
            cell = port;
            hasFound = true;
        }
        return hasFound;
    }

    private static bool HasPortAt(Build build, Vector2Int cell)
    {
        for (int i = 0; i < build.Nodes.Length; i++)
            if (build.GetPipeCell(i) == cell) return true;
        return false;
    }

    private static bool StartsAt(World world, PipeDraft draft, NodeDirection direction)
    {
        if (draft.Path.Count == 0) return false;
        Vector2Int start = draft.Path[0];
        ResourceKind kind = draft.GetKindTo(start);
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (world.TryGetPort(start, side, out NodeDefinition node, kind) && node.Direction == direction) return true;
        return false;
    }
}
