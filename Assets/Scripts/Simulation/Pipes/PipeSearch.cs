using System.Collections.Generic;
using UnityEngine;

// Looks for a way around everything between two cells, for PipeRouter. It finds a shortest one, and of those the one
// with the fewest bends. For that it keeps every cell four times, once for each direction it can be entered in: a
// "state". It first tries every way that is as short as it could be without anything in between, then every way that
// is two cells longer, and so on (a detour always costs an even number). So it hardly looks away from the end.
public class PipeSearch
{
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

    // For every cell in this attempt: 0 = not looked at yet, 1 = open, 2 = closed. Looking it up in the world is slow.
    private byte[] cells;

    // For every state
    private int[] rounds;     // how many cells it is from the start, 0 = not reached yet
    private int[] bends;      // on the way there
    private int[] previous;   // the state it was reached from, -1 = the start

    private List<int> current = new();   // the states of this round
    private List<int> next = new();
    private List<int> waiting = new();   // reached before, but only on a way of this length. The closest to the start first
    private List<int> later = new();     // only on a longer way

    public PipeSearch(World world, Vector2Int start, Vector2Int end, PipeSides leave, PipeSides arrive,
        bool flip, HashSet<Vector2Int> avoid, int margin)   // margin: how far a detour may leave the area between the cells
    {
        this.world = world;
        this.start = start;
        this.end = end;
        this.leave = leave;
        this.arrive = arrive;
        this.avoid = avoid;
        directions = flip ? ZFirst : XFirst;
        corner = Vector2Int.Min(start, end) - Vector2Int.one * margin;
        size = Vector2Int.Max(start, end) + Vector2Int.one * (margin + 1) - corner;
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
        cells = new byte[size.x * size.y];
        next.Clear();
        waiting.Clear();
        later.Clear();

        int length = GetDistance(start);   // of the ways it tries now
        for (int i = 0; i < directions.Length; i++)
            Visit(start, i, leave != PipeSides.None && directions[i] != leave ? 1 : 0, -1, 1, length);

        while (next.Count > 0 || waiting.Count > 0 || later.Count > 0)
        {
            SpreadOut(length);
            if (TryGetBestAtEnd(out int best))
            {
                WriteRoute(best, route);
                return true;
            }
            length += 2;
            (waiting, later) = (later, waiting);
            later.Clear();
        }
        return false;
    }

    // Reaches everything that can be on a way of this length
    private void SpreadOut(int length)
    {
        int first = 0;
        int round = 1;
        while (next.Count > 0 || first < waiting.Count)
        {
            if (next.Count == 0) round = GetRound(waiting[first]);
            (current, next) = (next, current);
            next.Clear();
            for (; first < waiting.Count && GetRound(waiting[first]) == round; first++)
                if (rounds[waiting[first]] == round) current.Add(waiting[first]);   // or it was reached sooner after all

            foreach (int state in current)
                if (GetCell(state) != end)
                    for (int i = 0; i < directions.Length; i++)
                        Visit(GetCell(state), i, bends[state] + (i == GetDirection(state) ? 0 : 1), state, round + 1, length);
            round++;
        }

        int GetRound(int state) => length - GetDistance(GetCell(state));
    }

    // False if there can't be a way, however it is made. The two ends spread out in turns until they meet. If one of
    // them is walled in it has nowhere to go after a few cells, and that saves searching the whole area for nothing.
    public bool CanMeet(PipeDefinition upgrade)
    {
        if ((long)size.x * size.y > MaxCells) return false;

        cells = new byte[size.x * size.y];
        this.avoidPorts = false;
        this.upgrade = upgrade;
        byte[] reachedBy = new byte[size.x * size.y];   // 1 = from the start, 2 = from the end
        Queue<Vector2Int> fromStart = new(), fromEnd = new();
        reachedBy[GetIndex(start)] = 1;
        reachedBy[GetIndex(end)] = 2;
        fromStart.Enqueue(start);
        fromEnd.Enqueue(end);

        while (fromStart.Count > 0 && fromEnd.Count > 0)
            if (Spread(fromStart, 1) || Spread(fromEnd, 2)) return true;
        return false;

        bool Spread(Queue<Vector2Int> edge, byte side)
        {
            Vector2Int from = edge.Dequeue();
            foreach (PipeSides direction in directions)
            {
                Vector2Int cell = from + direction.Offset();
                if (!IsInArea(cell)) continue;

                int index = GetIndex(cell);
                if (reachedBy[index] == side) continue;
                if (reachedBy[index] != 0) return true;
                if (!IsOpen(cell)) continue;
                reachedBy[index] = side;
                edge.Enqueue(cell);
            }
            return false;
        }
    }

    private bool IsOpen(Vector2Int cell)
    {
        int index = GetIndex(cell);
        if (cells[index] == 0) cells[index] = (byte)(PipeRouter.IsOpen(world, cell, avoid, avoidPorts, upgrade) ? 1 : 2);
        return cells[index] == 1;
    }

    // Steps from a cell in one direction, and remembers that if it is the best way to get there so far
    private void Visit(Vector2Int from, int direction, int bendCount, int fromState, int round, int length)
    {
        Vector2Int cell = from + directions[direction].Offset();
        if (cell == start || !IsInArea(cell)) return;

        int state = GetState(cell, direction);
        int before = rounds[state];
        if (before != 0 && (before < round || (before == round && bends[state] <= bendCount))) return;
        if (before != round)
        {
            if (cell != end && !IsOpen(cell)) return;
            (round + GetDistance(cell) == length ? next : later).Add(state);
        }
        rounds[state] = round;
        bends[state] = bendCount;
        previous[state] = fromState;
    }

    // The way with the fewest bends of all that got to the end
    private bool TryGetBestAtEnd(out int best)
    {
        best = -1;
        int fewestBends = int.MaxValue;
        for (int i = 0; i < directions.Length; i++)
        {
            int state = GetState(end, i);
            if (rounds[state] == 0) continue;

            int bendCount = bends[state] + (arrive != PipeSides.None && directions[i] != arrive ? 1 : 0);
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

    private int GetDistance(Vector2Int cell) => Mathf.Abs(end.x - cell.x) + Mathf.Abs(end.y - cell.y);

    private int GetIndex(Vector2Int cell) => (cell.y - corner.y) * size.x + (cell.x - corner.x);

    private int GetState(Vector2Int cell, int direction) => GetIndex(cell) * directions.Length + direction;

    private int GetDirection(int state) => state % directions.Length;

    private Vector2Int GetCell(int state)
    {
        int index = state / directions.Length;
        return corner + new Vector2Int(index % size.x, index / size.x);
    }
}
