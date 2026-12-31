using System;
using System.Collections.Generic;
using UnityEngine;

// The line of pipes that is being made: the cells the player has chosen so far, and what placing it would change.
public class PipeDraft
{
    // The start, plus what was drawn or led through corners. Empty = nothing started yet.
    public IReadOnlyList<Vector2Int> Path => path;
    public Vector2Int End => path[path.Count - 1];
    public int Revision { get; private set; }   // goes up when the path, the chosen pipe or the bend changes

    // Every cell that would change, for WorldController.PlacePipes
    public Dictionary<Vector2Int, PlannedPipe> Plan { get; } = new();
    public ResourceKind Kind { get; private set; }   // what the planned line carries

    private readonly WorldController worldController;
    private ResourceKind chosenKind = ResourceKind.Item;
    private int chosenTier = 1;
    private bool bendsOtherWay;   // which way an automatic corner goes
    private readonly List<Vector2Int> path = new();
    private readonly List<Vector2Int> line = new();   // the path and the automatic route after it

    private World World => worldController.World;

    public PipeDraft(WorldController worldController) => this.worldController = worldController;

    // Which pipe the player picked in the HUD
    public void Choose(ResourceKind kind, int tier)
    {
        chosenKind = kind;
        chosenTier = tier;
        Revision++;
    }

    public void BendOtherWay()
    {
        bendsOtherWay = !bendsOtherWay;
        Revision++;
    }

    public void Clear()
    {
        path.Clear();
        Revision++;
    }

    public void Start(Vector2Int cell)
    {
        path.Clear();
        path.Add(cell);
        Revision++;
    }

    // The chosen tier for this kind, null if there is none
    public PipeDefinition GetPipe(ResourceKind kind) => worldController.Registry.GetPipe(kind, chosenTier);

    // What the line has to carry because of where it started or a pipe it joined. Null = still open.
    public ResourceKind? GetFixedKind()
    {
        if (path.Count == 0) return null;
        ResourceKind? kind = World.GetPipeKind(path[0], chosenKind);
        for (int i = 1; i < path.Count && kind == null; i++)
            if (World.TryGetPipe(path[i], out Pipe pipe)) kind = pipe.Kind;
        return kind;
    }

    public ResourceKind GetKindTo(Vector2Int end) =>
        GetFixedKind() ?? World.GetPipeKind(end, chosenKind) ?? chosenKind;

    // True if a single pipe in this cell would join a port or another pipe. The cell has to be planned.
    public bool JoinsSomething(Vector2Int cell) =>
        (Plan.TryGetValue(cell, out PlannedPipe planned) && planned.Connections != PipeSides.None) ||
        World.GetPortSides(cell, Kind) != PipeSides.None;

    // ---- Drawing ----

    // Makes the path follow the cursor. Moving back over it takes pieces away again,
    // but coming back to the start from another side closes the loop.
    public void ExtendTo(Vector2Int target)
    {
        while (End != target)
        {
            if (!TryStepTo(target)) return;
            Revision++;
        }
    }

    private bool TryStepTo(Vector2Int target)
    {
        Vector2Int step = GetStep(target - End);
        PipeSides direction = End.Towards(End + step);
        bool hasCrossed = World.TryCrossJunction(End, direction, GetKindTo(target), out Vector2Int next);
        // The other side of a junction can be further than the cursor, and then the line would go back and forth
        if (hasCrossed && Vector2.Dot(target - next, step) < 0f) return TryGoAround(target);

        int visited = path.LastIndexOf(next);
        bool closesLoop = visited == 0 && path.Count > 3 && End != path[1];

        if (visited >= 0 && !closesLoop) path.RemoveRange(visited + 1, path.Count - visited - 1);
        else if (closesLoop || CanCross(next)) path.Add(next);
        else return TryGoAround(target);
        return true;
    }

    // One cell along the longest side of the gap
    private static Vector2Int GetStep(Vector2Int gap) => Mathf.Abs(gap.x) >= Mathf.Abs(gap.y)
        ? new Vector2Int(Math.Sign(gap.x), 0)
        : new Vector2Int(0, Math.Sign(gap.y));

    // Free ground, or a pipe the line can join
    private bool CanCross(Vector2Int cell)
    {
        if (World.IsFree(cell)) return true;
        return World.TryGetPipe(cell, out Pipe pipe) && (GetFixedKind() ?? pipe.Kind) == pipe.Kind;
    }

    // Something is in the way. Without a way around it the line waits until the cursor is somewhere reachable.
    private bool TryGoAround(Vector2Int target)
    {
        PipeDefinition definition = GetPipe(GetKindTo(target));
        if (definition == null || !PipeRouter.TryFindRoute(World, End, target, definition, bendsOtherWay,
            new HashSet<Vector2Int>(path), line)) return false;
        path.AddRange(line.GetRange(1, line.Count - 1));
        return true;
    }

    // ---- Planning ----
    // These fill Plan and return whether the line can be placed.

    // Only what is in the path
    public bool TryPlanPath()
    {
        line.Clear();
        line.AddRange(path);
        return TryPlanLine();
    }

    // The automatic route between two cells, after what is in the path already
    public bool TryPlanRoute(Vector2Int start, Vector2Int end, bool looksFar)
    {
        PipeDefinition definition = GetPipe(GetKindTo(end));
        if (definition == null) return false;

        bool hasCorners = path.Count > 1;
        PipeSides heading = hasCorners ? path[path.Count - 2].Towards(start) : PipeSides.None;
        HashSet<Vector2Int> avoid = hasCorners ? new HashSet<Vector2Int>(path) : null;
        if (!PipeRouter.TryFindRoute(World, start, end, definition, bendsOtherWay, avoid, line, heading,
            looksFar)) return false;

        if (hasCorners) line.InsertRange(0, path.GetRange(0, path.Count - 1));
        return TryPlanLine();
    }

    private bool TryPlanLine()
    {
        Kind = GetKindTo(line[line.Count - 1]);
        PipeDefinition definition = GetPipe(Kind);
        return definition != null && PipePlanner.TryPlan(World, line, definition, Plan);
    }

    // For showing a line that isn't possible: two single pipes, and the path up to the last corner if there is one
    public void PlanOnlyEnds(Vector2Int start, Vector2Int end, bool withPath)
    {
        PipeDefinition definition = GetPipe(GetKindTo(end));
        Plan.Clear();
        if (withPath && path.Count > 1 && definition != null) PipePlanner.TryPlan(World, path, definition, Plan);
        PlannedPipe single = new(definition, PipeSides.None);
        Plan.TryAdd(start, single);
        Plan.TryAdd(end, single);
    }

    // Makes the automatic route a part of the path, so the next one starts at its end
    public void KeepLineAsPath()
    {
        path.Clear();
        path.AddRange(line);
        Revision++;
    }
}
