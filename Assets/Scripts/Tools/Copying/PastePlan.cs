using System.Collections.Generic;
using UnityEngine;

// What pasting a copy in one spot would do. The preview and the placement both use it, so they always match.
public class PastePlan
{
    // In the order of the copy
    public List<bool> DoesBuildFit { get; } = new();
    public List<bool> DoesPipeFit { get; } = new();

    public Dictionary<Vector2Int, PlannedPipe> Cells { get; } = new();   // for WorldController.PlacePipes
    public bool Fits { get; private set; }
    public bool HasWrongMode { get; private set; }   // there is a sandbox building in it, and the player went back to Normal

    private World world;
    private BuildCopy copy;
    private Vector2Int origin;
    private HashSet<int> ignored;

    // origin is where the bottom-left cell of the copy goes. Things in ignored count as gone, for moving
    // something onto a part of its old place. It can be null.
    public void Fill(World world, BuildCopy copy, Vector2Int origin, HashSet<int> ignored)
    {
        this.world = world;
        this.copy = copy;
        this.origin = origin;
        this.ignored = ignored;
        HasWrongMode = false;
        DoesBuildFit.Clear();
        DoesPipeFit.Clear();
        Cells.Clear();

        foreach (BuildCopy.CopiedBuild build in copy.Builds)
        {
            bool isWrongMode = IsWrongMode(build);
            HasWrongMode |= isWrongMode;
            DoesBuildFit.Add(!isWrongMode && IsFree(origin + build.Position, build.Size));
        }

        bool hasChanges = copy.Builds.Count > 0;
        foreach (BuildCopy.CopiedPipe pipe in copy.Pipes) hasChanges |= PlanPipe(pipe);
        foreach (BuildCopy.CopiedPipe pipe in copy.Pipes) hasChanges |= JoinPipesAround(pipe);

        if (!hasChanges)   // exactly these pipes are here already
            for (int i = 0; i < DoesPipeFit.Count; i++) DoesPipeFit[i] = false;
        Fits = !DoesBuildFit.Contains(false) && !DoesPipeFit.Contains(false);
    }

    // Something that moves was there already, so that may stay
    private bool IsWrongMode(BuildCopy.CopiedBuild build) => ignored == null && build.Definition.IsSandbox && !world.IsSandbox;

    // Like JoinPipesAround it returns whether this changes what is there now
    private bool PlanPipe(BuildCopy.CopiedPipe pipe)
    {
        Vector2Int cell = origin + pipe.Position;
        if (!TryGetPipe(cell, out Pipe under))
        {
            bool isFree = IsFree(cell, Vector2Int.one);
            DoesPipeFit.Add(isFree);
            if (isFree) Cells[cell] = new PlannedPipe(pipe.Definition, pipe.Connections);
            return isFree;
        }

        // On top of a pipe of the same kind they become one, like when drawing over it
        bool isSameKind = under.Kind == pipe.Definition.Kind;
        DoesPipeFit.Add(isSameKind);
        if (!isSameKind) return false;

        PlannedPipe planned = new(under.CanUpgradeTo(pipe.Definition) ? pipe.Definition : under.Definition,
            pipe.Connections | under.Connections);
        Cells[cell] = planned;
        return planned.Definition != under.Definition || planned.Connections != under.Connections;
    }

    private bool JoinPipesAround(BuildCopy.CopiedPipe pipe)
    {
        Vector2Int cell = origin + pipe.Position;
        if (!Cells.ContainsKey(cell)) return false;

        bool hasChanges = false;
        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = cell + side.Offset();
            if (copy.HasPipeAt(next - origin) || !TryGetPipe(next, out Pipe other) ||
                other.Kind != pipe.Definition.Kind) continue;

            // One of the two has to point at the other, the same as when drawing
            bool isPointedAt = world.IsFree(cell) && world.GetStraightExit(next, other.Kind) == side.Opposite();
            if (!pipe.Open.Has(side) && !isPointedAt) continue;

            if (!Cells.TryGetValue(next, out PlannedPipe joined))
                joined = new PlannedPipe(other.Definition, other.Connections);
            hasChanges |= !joined.Connections.Has(side.Opposite());
            Cells[cell] = Cells[cell].With(side);
            Cells[next] = joined.With(side.Opposite());
        }
        return hasChanges;
    }

    private bool IsFree(Vector2Int position, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
            {
                int instanceID = world.Cells[position.x + x, position.y + y];
                if (instanceID != 0 && !IsIgnored(instanceID)) return false;
            }
        return true;
    }

    private bool TryGetPipe(Vector2Int cell, out Pipe pipe) =>
        world.TryGetPipe(cell, out pipe) && !IsIgnored(pipe.InstanceID);

    private bool IsIgnored(int instanceID) => ignored != null && ignored.Contains(instanceID);
}
