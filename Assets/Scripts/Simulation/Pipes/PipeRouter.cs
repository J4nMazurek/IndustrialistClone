using System;
using System.Collections.Generic;
using UnityEngine;

// Finds the way between two cells: shortest first, then the one with the fewest bends.
public static class PipeRouter
{
    // How many cells a detour may leave the area between both ends. The far one gets around the biggest machines with
    // the lines next to them, but takes too long to do for every cell the mouse goes over.
    private const int NearMargin = 16;
    private const int FarMargin = 96;

    // Start and end are always allowed, so check those first. Everything in between has to be free.
    // Only if there is no such way, the route runs through pipes that definition would upgrade.
    // flip bends the other way round where both ways are possible. avoid can be null.
    // heading is the direction a line that isn't placed yet arrives at the start in.
    // looksFar: if there is no way nearby, also try a long way around.
    public static bool TryFindRoute(World world, Vector2Int start, Vector2Int end, PipeDefinition definition,
        bool flip, HashSet<Vector2Int> avoid, List<Vector2Int> route, PipeSides heading = PipeSides.None,
        bool looksFar = false)
    {
        route.Clear();
        route.Add(start);
        if (start == end) return true;

        PipeSides leave = heading != PipeSides.None ? heading : world.GetStraightExit(start, definition.Kind);
        PipeSides arrive = world.GetStraightExit(end, definition.Kind).Opposite();
        if (TryOneCorner(world, start, end, definition.Kind, leave, arrive, flip, avoid, route)) return true;

        return TrySearch(NearMargin) || (looksFar && TrySearch(FarMargin));

        // Rather go around cells in front of a port, a pipe there would connect to it or block it
        bool TrySearch(int margin)
        {
            PipeSearch search = new(world, start, end, leave, arrive, flip, avoid, margin);
            return search.CanMeet(definition) &&
                (search.TryFind(route, true, null) ||
                search.TryFind(route, false, null) ||
                search.TryFind(route, false, definition));
        }
    }

    // True if a pipe can go through a cell. upgrade: also through pipes this one can replace, null = only free cells.
    public static bool IsOpen(World world, Vector2Int cell, HashSet<Vector2Int> avoid, bool avoidPorts,
        PipeDefinition upgrade)
    {
        if (!world.IsFree(cell) && !(world.TryGetPipe(cell, out Pipe pipe) && pipe.CanUpgradeTo(upgrade))) return false;
        if (avoid != null && avoid.Contains(cell)) return false;
        return !avoidPorts || !world.IsInFrontOfPort(cell);
    }

    // Most lines are a straight or a single corner, which needs no search. Only these go through junctions.
    private static bool TryOneCorner(World world, Vector2Int start, Vector2Int end, ResourceKind kind,
        PipeSides leave, PipeSides arrive, bool flip, HashSet<Vector2Int> avoid, List<Vector2Int> route)
    {
        List<Vector2Int> alongX = new();   // first along X and then along Z
        List<Vector2Int> alongZ = new();
        bool isXFree = TryWalk(world, start, new Vector2Int(end.x, start.y), end, kind, avoid, alongX);
        bool isZFree = TryWalk(world, start, new Vector2Int(start.x, end.y), end, kind, avoid, alongZ);
        if (!isXFree && !isZFree) return false;

        bool usesZ = isZFree;
        if (isXFree && isZFree)
        {
            bool hasZFewerBends = CountBends(alongZ, leave, arrive) < CountBends(alongX, leave, arrive);
            usesZ = hasZFewerBends != flip;
        }

        route.Clear();
        route.AddRange(usesZ ? alongZ : alongX);
        return true;
    }

    // Goes straight to the corner and from there straight to the end
    private static bool TryWalk(World world, Vector2Int start, Vector2Int corner, Vector2Int end,
        ResourceKind kind, HashSet<Vector2Int> avoid, List<Vector2Int> route)
    {
        route.Add(start);
        return TryWalkStraight(world, corner, end, kind, avoid, route) &&
            TryWalkStraight(world, end, end, kind, avoid, route);
    }

    private static bool TryWalkStraight(World world, Vector2Int target, Vector2Int end, ResourceKind kind,
        HashSet<Vector2Int> avoid, List<Vector2Int> route)
    {
        Vector2Int cell = route[route.Count - 1];
        Vector2Int step = new(Math.Sign(target.x - cell.x), Math.Sign(target.y - cell.y));
        PipeSides direction = cell.Towards(cell + step);
        while (cell != target)
        {
            bool hasCrossed = world.TryCrossJunction(cell, direction, kind, out cell);
            if (Vector2.Dot(target - cell, step) < 0f) return false;   // the junction leads past the target

            // The cells on both sides of a junction are in front of its ports, but there that is the point
            bool isAtJunction = hasCrossed || world.TryCrossJunction(cell, direction, kind, out _);
            if (cell != end && !IsOpen(world, cell, avoid, !isAtJunction, null)) return false;
            route.Add(cell);
        }
        return true;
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
}
