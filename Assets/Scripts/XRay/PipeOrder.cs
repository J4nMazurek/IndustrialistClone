using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

// Puts the cells of one pipe network in a row from the outputs to the inputs. Every arrow then goes from
// the lower cell to the higher one, so each joined pair has an arrow and they can't go round in circles.
//
// 1. One long way through goes first, the main line.
// 2. Every other cell belongs to the closest port, or to the closest cell of the main line: its root.
// 3. Wherever two joined cells have different roots, the whole way between those roots goes in between them.
//    So every cell on it gets a lower and a higher neighbour: an arrow in and an arrow out.
// 4. What is left hangs on one single cell of the row. Those are dead ends: they come last, so things
//    spread into them.
//
// An example, with an output at a and an input at c:
//
//        x - y              1. a b c            the main line
//        |   |              2. x belongs to b, and y to c
//    a - b - c              3. a b x y c        x and y are joined, so the way b x y c goes in between
//        |                  4. a b x y c d      d is a dead end
//        d
public class PipeOrder
{
    // The ends of the row. They aren't pipes but stand for all outputs and all inputs.
    public PipeCell First { get; } = new(null);
    public PipeCell Last { get; } = new(null);

    private int rowCount;
    private List<PipeCell> cells;                      // of the current network
    private readonly List<PipeCell> reached = new();   // the same ones, the closest to a port first

    [NoAutoStaticsCleanup]
    private static readonly Predicate<PipeCell> HasPort = cell => cell.HasOutput || cell.HasInput;

    // False if the network has no ports, because then nothing goes anywhere
    public bool TryOrder(List<PipeCell> network)
    {
        cells = network;
        foreach (PipeCell cell in cells) cell.Root = cell.Parent = null;
        First.Root = First;
        Last.Root = Last;
        First.Next = Last;
        Last.Previous = First;
        rowCount = 0;
        SpreadRanks();

        InsertMainLine();
        StartAtPorts();
        if (reached.Count == 0) return false;

        FindRoots();
        InsertWaysThrough();
        InsertDeadEnds();
        return true;
    }

    // A long way between an output and an input goes first, so a bus with machines all along it has one direction.
    // One end is the port at the far end of the network, the other one the furthest port it can go with.
    private void InsertMainLine()
    {
        PipeCell port = cells.Find(HasPort);
        if (port == null) return;
        PipeCell from = FindFurthestPort(port, true, true);
        PipeCell to = FindFurthestPort(from, from.HasInput, from.HasOutput);
        if (to == null) return;   // only outputs or only inputs

        bool startsAtOutput = from.HasOutput && to.HasInput;
        for (PipeCell cell = to; cell != First; cell = cell.Parent)
        {
            if (startsAtOutput) InsertAfter(First, cell);
            else InsertBefore(Last, cell);
            cell.Root = cell;
        }
    }

    // Parent is the way back afterwards, up to First
    private PipeCell FindFurthestPort(PipeCell from, bool canBeOutput, bool canBeInput)
    {
        foreach (PipeCell cell in cells) cell.Parent = null;
        from.Parent = First;
        reached.Clear();
        reached.Add(from);

        PipeCell furthest = null;
        for (int i = 0; i < reached.Count; i++)
        {
            PipeCell cell = reached[i];
            if ((canBeOutput && cell.HasOutput) || (canBeInput && cell.HasInput)) furthest = cell;
            foreach (PipeCell next in cell.Joined)
            {
                if (next == null || next.Parent != null) continue;
                next.Parent = cell;
                reached.Add(next);
            }
        }
        return furthest;
    }

    // The main line and all other cells at a port are where the search for the closest root starts
    private void StartAtPorts()
    {
        reached.Clear();
        foreach (PipeCell cell in cells)
        {
            cell.IsNearInput = !cell.HasOutput;
            if (cell.Root != cell)   // not on the main line
            {
                if (!HasPort(cell)) continue;
                cell.Root = cell.Parent = cell.HasOutput ? First : Last;
                if (cell.HasOutput && cell.HasInput)   // the way through is only this cell
                {
                    InsertBefore(Last, cell);
                    cell.Root = cell;
                }
            }
            reached.Add(cell);
        }
    }

    private void FindRoots()
    {
        for (int i = 0; i < reached.Count; i++)
        {
            PipeCell cell = reached[i];
            foreach (PipeCell next in cell.Joined)
            {
                if (next == null || next.Root != null) continue;
                next.Root = cell.Root;
                next.Parent = cell;
                next.IsNearInput = cell.IsNearInput;
                reached.Add(next);
            }
        }
    }

    // A cell that got into the row is a closer root for what hangs on it, so this goes on until nothing changes.
    // Loops that need a stretch to go against the way of its closest port are the last resort: only when nothing else
    // is left. That looks tidier.
    private void InsertWaysThrough()
    {
        bool isLastResort = false;
        while (true)
        {
            bool hasChanged = false;
            foreach (PipeCell cell in reached)
            {
                // A cell always comes after its parent here, so the root of that one is up to date
                if (cell.Root != cell) cell.Root = cell.Parent.Root;
                foreach (PipeCell next in cell.Joined)
                    if (next != null && next.Root != cell.Root)
                        hasChanged |= TryInsertWay(cell, next, isLastResort);
            }
            if (!hasChanged && isLastResort) return;
            isLastResort = !hasChanged;
        }
    }

    // Two joined cells with different roots are a way through that isn't in the row yet. In the example at the top
    // those are x and y, with the roots b and c. The half on the lower root (x) goes right after it, and the half on
    // the higher root (y) right before it. False if there is nothing to do, or not yet.
    private bool TryInsertWay(PipeCell one, PipeCell other, bool isLastResort)
    {
        // Things go away from outputs and towards inputs. If one half is near an output and the other near an input,
        // both already go the right way. If they are near the same kind of port, one of the halves has to go against
        // it. Unless that half is no more than its root (endsHere), because then there is nothing to turn around.
        bool isOneSided = one.IsNearInput == other.IsNearInput;
        if (!isLastResort && isOneSided && one.Root != one && other.Root != other) return false;

        PipeCell oneRoot = FindRoot(one);
        PipeCell otherRoot = FindRoot(other);
        if (oneRoot == otherRoot || (oneRoot == one && otherRoot == other)) return false;

        bool isOneLower = oneRoot.Rank < otherRoot.Rank;
        PipeCell lower = isOneLower ? one : other;
        PipeCell higher = isOneLower ? other : one;
        PipeCell lowerRoot = isOneLower ? oneRoot : otherRoot;
        PipeCell higherRoot = isOneLower ? otherRoot : oneRoot;

        bool endsHere = lower.IsNearInput ? lower == lowerRoot : higher == higherRoot;
        if (!isLastResort && isOneSided && !endsHere) return false;

        for (PipeCell cell = lower; cell != lowerRoot; cell = cell.Parent)
        {
            InsertAfter(lowerRoot, cell);
            cell.Root = cell;
        }
        for (PipeCell cell = higher; cell != higherRoot; cell = cell.Parent)
        {
            InsertBefore(higherRoot, cell);
            cell.Root = cell;
        }
        return true;
    }

    // Root can be out of date while cells are put into the row
    private static PipeCell FindRoot(PipeCell cell)
    {
        while (cell.Root != cell) cell = cell.Parent;
        return cell;
    }

    // Without outputs it is the other way round: things come from the loose ends
    private void InsertDeadEnds()
    {
        bool hasOutput = false;
        foreach (PipeCell cell in cells) hasOutput |= cell.HasOutput;

        foreach (PipeCell cell in reached)
        {
            if (cell.Root == cell) continue;
            if (hasOutput) InsertBefore(Last, cell);
            else InsertAfter(First, cell);
        }
    }

    private void InsertAfter(PipeCell previous, PipeCell cell)
    {
        if (previous.Next.Rank - previous.Rank < 2) SpreadRanks();
        PipeCell next = previous.Next;
        cell.Previous = previous;
        cell.Next = next;
        cell.Rank = previous.Rank + (next.Rank - previous.Rank) / 2;
        previous.Next = next.Previous = cell;
        rowCount++;
    }

    private void InsertBefore(PipeCell next, PipeCell cell) => InsertAfter(next.Previous, cell);

    // Makes room between all ranks. Rarely needed, because there are so many numbers.
    private void SpreadRanks()
    {
        long distance = (1L << 62) / (rowCount + 1);
        long rank = 0;
        for (PipeCell cell = First; cell != Last; cell = cell.Next)
        {
            cell.Rank = rank;
            rank += distance;
        }
        Last.Rank = rank;
    }
}
