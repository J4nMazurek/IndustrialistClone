using UnityEngine;

// The hints of PipeTool: what a click does in the cell under the cursor, or why it can't.
public static class PipeHints
{
    public const string Start = "Click where the pipe starts, or hold and drag to draw it";

    // isBoxedIn = there is no room to go on from here, but a single pipe may fill the gap
    public static string DescribeStart(World world, PipeDraft draft, Vector2Int cell, bool isUsable, bool isBoxedIn)
    {
        if (!isUsable)
            return world.TryGetBuild(cell, out Build build)
                ? $"The {build.Definition.Title} has no free port here"
                : "There is no room for a pipe here";

        if (isBoxedIn) return "Click to fill this gap";
        bool canUpgrade = world.TryGetPipe(cell, out Pipe pipe) && pipe.CanUpgradeTo(draft.GetPipe(pipe.Kind));
        return canUpgrade ? "Click to upgrade this pipe, or drag to carry on from it" : Start;
    }

    public static string DescribeDrawing(bool isOnlyStart, bool isValid)
    {
        if (isOnlyStart) return "Drag to draw, or let go and click where it ends";
        return isValid ? "Let go to place, right click to cancel" : "This line can't go here, right click to cancel";
    }

    public static string DescribeEnd(World world, PipeDraft draft, Vector2Int cell, bool isValid, bool isChainHeld)
    {
        if (cell == draft.End)
            return draft.Path.Count > 1
                ? "Click the next corner, or let go of Shift to place"
                : "Click where it ends, right click to cancel";
        if (isValid)
            return isChainHeld
                ? "Click to add a corner, let go of Shift to place"
                : "Click to place, R to bend the other way, Shift+click for a corner";

        bool isOtherKind = world.TryGetPipe(cell, out Pipe pipe) &&
            draft.GetFixedKind() is ResourceKind kind && kind != pipe.Kind;
        if (isOtherKind) return "Item pipes and fluid pipes can't be joined, but a junction lets them cross";
        return world.TryGetBuild(cell, out Build build)
            ? $"The {build.Definition.Title} has no free port that fits"
            : "There is no way to get there";
    }
}
