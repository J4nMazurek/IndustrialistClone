using System.Collections.Generic;
using UnityEngine;

// Looks for a way around everything between two cells, for PipeRouter. It spreads out from the start, one cell
// further every round, so the first way that gets to the end is a shortest one. Of those it takes the one with the
// fewest bends. For that it keeps every cell four times, once for each direction it can be entered in: a "state".
public class PipeSearch
{
    private const int Margin = 16;         // how far a detour may leave the area between the two cells
    private const int MaxCells = 200000;   // keeps a search across the whole map from freezing the game

    private static readonly PipeSides[] XFirst =
        { PipeSides.East, PipeSides.West, PipeSides.North, PipeSides.South };
    private static readonly PipeSides[] ZFirst =
        { PipeSides.North, PipeSides.South, PipeSides.East, PipeSides.West };

    private readonly World world;
    private readonly Vector2Int start;
    private readonly Vector2Int end;
    private readonly PipeSides leave;           // directions that need no bend at the start and the end, or None
    private readonly PipeSides arrive;
    private readonly PipeSides[] directions;    // of two equal ways, the one that is first in here wins
    private readonly HashSet<Vector2Int> avoid;

    private readonly Vector2Int corner;         // of the area it looks in
    private readonly Vector2Int size;

    // Different in every attempt
    private bool avoidPorts;
    private PipeDefinition upgrade;

    // For every state
    private int[] rounds;     // in which round it was reached, 0 = not yet
    private int[] bends;      // on the way there
    private int[] previous;   // the state it was reached from, -1 = the start

    private List<int> current = new();   // the states that were reached in the last round
    private List<int> next = new();

    public PipeSearch(World world, Vector2Int start, Vector2Int end, PipeSides leave, PipeSides arrive,
        bool flip, HashSet<Vector2Int> avoid)
    {
        this.world = world;
        this.start = start;
        this.end = end;
        this.leave = leave;
        this.arrive = arrive;
        this.avoid = avoid;
        directions = flip ? ZFirst : XFirst;
        corner = Vector2Int.Min(start, end) - Vector2Int.one * Margin;
        size = Vector2Int.Max(start, end) + Vector2Int.one * (Margin + 1) - corner;
    }

    // avoidPorts: not through cells in front of a port. upgrade: also through pipes this one can replace, or null.
    public bool TryFind(List<Vector2Int> route, bool avoidPorts, PipeDefinition upgrade)
    {
        if ((long)size.x * size.y > MaxCells) return false;

        this.avoidPorts = avoidPorts;
        this.upgrade = upgrade;
        int stateCount = size.x * size.y * directions.Length;
        rounds = new int[stateCount];
        bends ??= new int[stateCount];      // only read where rounds isn't 0, so these can be used again
        previous ??= new int[stateCount];
        next.Clear();

        for (int i = 0; i < directions.Length; i++)
            Visit(start, i, leave != PipeSides.None && directions[i] != leave ? 1 : 0, -1, 1);

        for (int round = 2; next.Count > 0; round++)
        {
            (current, next) = (next, current);
            next.Clear();
            if (TryGetBestAtEnd(out int best))
            {
                WriteRoute(best, route);
                return true;
            }

            foreach (int state in current)
                for (int i = 0; i < directions.Length; i++)
                    Visit(GetCell(state), i, bends[state] + (i == GetDirection(state) ? 0 : 1), state, round);
        }
        return false;
    }

    // Steps from a cell in one direction, and remembers that if it is the best way to get there so far
    private void Visit(Vector2Int from, int direction, int bendCount, int fromState, int round)
    {
        Vector2Int cell = from + directions[direction].Offset();
        if (cell == start || !IsInArea(cell)) return;

        int state = GetState(cell, direction);
        bool isReached = rounds[state] != 0;
        if (isReached && (rounds[state] != round || bends[state] <= bendCount)) return;
        if (!isReached)
        {
            if (cell != end && !PipeRouter.IsOpen(world, cell, avoid, avoidPorts, upgrade)) return;
            next.Add(state);
        }
        rounds[state] = round;
        bends[state] = bendCount;
        previous[state] = fromState;
    }

    // The way with the fewest bends of all that got to the end in the last round
    private bool TryGetBestAtEnd(out int best)
    {
        best = -1;
        int fewestBends = int.MaxValue;
        foreach (int state in current)
        {
            if (GetCell(state) != end) continue;

            bool isBend = arrive != PipeSides.None && directions[GetDirection(state)] != arrive;
            int bendCount = bends[state] + (isBend ? 1 : 0);
            if (bendCount >= fewestBends) continue;
            fewestBends = bendCount;
            best = state;
        }
        return best >= 0;
    }

    private void WriteRoute(int last, List<Vector2Int> route)
    {
        route.Clear();
        for (int state = last; state >= 0; state = previous[state]) route.Add(GetCell(state));
        route.Add(start);
        route.Reverse();
    }

    private bool IsInArea(Vector2Int cell) =>
        cell.x >= corner.x && cell.y >= corner.y && cell.x < corner.x + size.x && cell.y < corner.y + size.y;

    private int GetState(Vector2Int cell, int direction) =>
        ((cell.y - corner.y) * size.x + (cell.x - corner.x)) * directions.Length + direction;

    private int GetDirection(int state) => state % directions.Length;

    private Vector2Int GetCell(int state)
    {
        int index = state / directions.Length;
        return corner + new Vector2Int(index % size.x, index / size.x);
    }
}
