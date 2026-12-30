using System.Collections.Generic;
using UnityEngine;

// Turns the plan for a line of pipes into the ghosts of the preview.
public class PipeLinePreview
{
    private readonly List<Ghost> ghosts = new();

    public void Show(World world, PlacementPreview preview, Dictionary<Vector2Int, PlannedPipe> plan,
        Vector2Int start, Vector2Int end, bool isValid)
    {
        ghosts.Clear();
        int endIndex = -1;
        foreach ((Vector2Int cell, PlannedPipe planned) in plan)
        {
            bool isAlwaysShown = cell == end || (!isValid && cell == start);
            if (!TryGetPiece(world, plan, cell, planned, isAlwaysShown, out PipePiece piece)) continue;
            if (cell == end) endIndex = ghosts.Count;
            ghosts.Add(Ghost.Of(piece, cell, isValid));
        }
        if (endIndex >= 0) MoveToEnd(endIndex);
        preview.ShowGhosts(ghosts);
    }

    // The preview wants the piece under the cursor last
    private void MoveToEnd(int index)
    {
        Ghost ghost = ghosts[index];
        ghosts.RemoveAt(index);
        ghosts.Add(ghost);
    }

    private static bool TryGetPiece(World world, Dictionary<Vector2Int, PlannedPipe> plan, Vector2Int cell,
        PlannedPipe planned, bool isAlwaysShown, out PipePiece piece)
    {
        piece = default;
        PipeDefinition definition = planned.Definition;
        PipeSides connections = planned.Connections;
        if (world.TryGetPipe(cell, out Pipe pipe))
        {
            // Only gets a ghost under the cursor or when it is upgraded. That ghost keeps the shape
            // of the old pipe, because the slimmer tier 2 would be hidden inside it.
            if (!isAlwaysShown && pipe.Definition == definition) return false;
            definition = pipe.Definition;
            connections |= pipe.Connections;
        }
        if (definition == null) return false;   // there is no pipe of this kind and tier

        piece = definition.GetPiece(connections, world.GetPortSides(cell, definition.Kind),
            world.GetThinnerSides(cell, definition, connections, plan));
        return true;
    }
}
