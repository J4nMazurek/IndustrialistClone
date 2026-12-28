using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// Finds the way between two cells: shortest first, then the one with the fewest bends.
public static class PipeRouter
{
    private const int Margin = 16;         // how far a detour may leave the area between the two cells
    private const int MaxCells = 200000;   // keeps a search across the whole map from freezing the game

    private static readonly PipeSides[] XFirst =
        { PipeSides.East, PipeSides.West, PipeSides.North, PipeSides.South };
    private static readonly PipeSides[] ZFirst =
        { PipeSides.North, PipeSides.South, PipeSides.East, PipeSides.West };

    [NoAutoStaticsCleanup]
    private static readonly List<Vector2Int> other = new();

    // Start and end are always allowed, so check those first. Everything in between has to be free.
    // Only if there is no such way, the route runs through pipes that definition would upgrade.
    // flip bends the other way round where both ways are possible. avoid can be null.
    // heading is the direction a line that isn't placed yet arrives at the start in.
    public static bool TryFindRoute(World world, Vector2Int start, Vector2Int end, PipeDefinition definition,
        bool flip, HashSet<Vector2Int> avoid, List<Vector2Int> route, PipeSides heading = PipeSides.None)
    {
        ResourceKind kind = definition.Kind;
        route.Clear();
        route.Add(start);
        if (start == end) return true;

        PipeSides leave = heading != PipeSides.None ? heading : world.GetStraightExit(start, kind);
        PipeSides arrive = world.GetStraightExit(end, kind).Opposite();

        // Most lines are a straight or a single corner, which needs no search
        bool xFree = TryCorner(world, start, end, true, avoid, route);
        bool zFree = TryCorner(world, start, end, false, avoid, other);
        if (xFree && zFree)
        {
            bool useZ = CountBends(other, leave, arrive) < CountBends(route, leave, arrive);
            if (useZ != flip) Copy(other, route);
            return true;
        }
        if (xFree) return true;
        if (zFree) { Copy(other, route); return true; }

        // Rather go around cells in front of a port, a pipe there would connect to it or block it
        return Search(world, start, end, leave, arrive, flip, avoid, true, null, route) ||
               Search(world, start, end, leave, arrive, flip, avoid, false, null, route) ||
               Search(world, start, end, leave, arrive, flip, avoid, false, definition, route);
    }

    private static void Copy(List<Vector2Int> from, List<Vector2Int> to)
    {
        to.Clear();
        to.AddRange(from);
    }

    // upgrade: also go through pipes this one can replace. Null = only through free cells.
    private static bool IsOpen(World world, Vector2Int cell, HashSet<Vector2Int> avoid, bool avoidPorts,
        PipeDefinition upgrade) =>
        (world.IsFree(cell) || (world.TryGetPipe(cell, out Pipe pipe) && pipe.CanUpgradeTo(upgrade))) &&
        (avoid == null || !avoid.Contains(cell)) &&
        !(avoidPorts && world.IsInFrontOfPort(cell));

    private static bool TryCorner(World world, Vector2Int start, Vector2Int end, bool xFirst,
        HashSet<Vector2Int> avoid, List<Vector2Int> route)
    {
        route.Clear();
        route.Add(start);
        Vector2Int corner = xFirst ? new Vector2Int(end.x, start.y) : new Vector2Int(start.x, end.y);
        return Walk(corner) && Walk(end);

        bool Walk(Vector2Int target)
        {
            Vector2Int cell = route[route.Count - 1];
            Vector2Int step = new(System.Math.Sign(target.x - cell.x), System.Math.Sign(target.y - cell.y));
            while (cell != target)
            {
                cell += step;
                if (cell != end && !IsOpen(world, cell, avoid, true, null)) return false;
                route.Add(cell);
            }
            return true;
        }
    }

    private static int CountBends(List<Vector2Int> route, PipeSides leave, PipeSides arrive)
    {
        int bends = 0;
        PipeSides direction = leave;
        for (int i = 1; i < route.Count; i++)
        {
            PipeSides next = route[i - 1].Towards(route[i]);
            if (direction != PipeSides.None && next != direction) bends++;
            direction = next;
        }
        if (arrive != PipeSides.None && direction != arrive) bends++;
        return bends;
    }

    // Breadth first, one cell of length per round. A state is a cell plus the direction it was
    // entered in, so bends can be compared between routes of the same length.
    private static bool Search(World world, Vector2Int start, Vector2Int end, PipeSides leave, PipeSides arrive,
        bool flip, HashSet<Vector2Int> avoid, bool avoidPorts, PipeDefinition upgrade, List<Vector2Int> route)
    {
        Vector2Int min = Vector2Int.Min(start, end) - Vector2Int.one * Margin;
        Vector2Int size = Vector2Int.Max(start, end) + Vector2Int.one * (Margin + 1) - min;
        if ((long)size.x * size.y > MaxCells) return false;

        PipeSides[] order = flip ? ZFirst : XFirst;
        int states = size.x * size.y * 4;
        int[] round = new int[states];      // 0 = not reached yet
        int[] bends = new int[states];
        int[] previous = new int[states];
        List<int> current = new(), next = new();

        for (int d = 0; d < 4; d++)
            Visit(start, d, leave != PipeSides.None && order[d] != leave ? 1 : 0, -1, 1);

        for (int length = 2; next.Count > 0; length++)
        {
            (current, next) = (next, current);
            next.Clear();

            int best = -1, bestBends = int.MaxValue;
            foreach (int state in current)
            {
                if (CellOf(state) != end) continue;
                int total = bends[state] + (arrive != PipeSides.None && order[state % 4] != arrive ? 1 : 0);
                if (total < bestBends) { best = state; bestBends = total; }
            }
            if (best >= 0)
            {
                route.Clear();
                for (int state = best; state >= 0; state = previous[state]) route.Add(CellOf(state));
                route.Add(start);
                route.Reverse();
                return true;
            }

            foreach (int state in current)
                for (int d = 0; d < 4; d++)
                    Visit(CellOf(state), d, bends[state] + (d == state % 4 ? 0 : 1), state, length);
        }
        return false;

        Vector2Int CellOf(int state) => min + new Vector2Int(state / 4 % size.x, state / 4 / size.x);

        void Visit(Vector2Int from, int d, int bendCount, int fromState, int length)
        {
            Vector2Int cell = from + order[d].Offset();
            Vector2Int local = cell - min;
            if (local.x < 0 || local.y < 0 || local.x >= size.x || local.y >= size.y || cell == start) return;

            int state = (local.y * size.x + local.x) * 4 + d;
            if (round[state] != 0 && (round[state] != length || bends[state] <= bendCount)) return;
            if (round[state] == 0)
            {
                if (cell != end && !IsOpen(world, cell, avoid, avoidPorts, upgrade)) return;
                next.Add(state);
            }
            round[state] = length;
            bends[state] = bendCount;
            previous[state] = fromState;
        }
    }
}
