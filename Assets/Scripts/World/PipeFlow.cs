using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// Works out what belongs together in the pipes and which way things go through them, for BlueprintView.
// The game itself doesn't need this, because joined pipes share their contents.
//
// It only looks at the pipes and the machine ports, never at what is inside, so arrows don't flicker.
// PipeContents works out what is inside and how fast that goes.
// All cells of a network are put in one order and every arrow goes from the lower cell to the higher one.
// So every joined pair has an arrow, and they can't go round in circles.
public class PipeFlow
{
    public const int Tints = 4;

    public class Cell
    {
        public Pipe Pipe;
        public PipeSides Ports;      // sides with a machine's port
        public PipeSides Outputs;    // the ones of those that are a machine's output
        public PipeSides Out;        // sides where things leave for the next pipe
        public PipeSides MovesIn, MovesOut;   // the way through, ports included. None in a dead end: nothing moves there.
        public float Order;          // goes up along the arrows, by 1 per cell where it can
        public int Group;            // pipes that are joined have the same one
        public bool IsStart, IsEnd;  // at a machine's output, at a machine's input
        public bool FromOutput, ToInput;   // the arrows lead here from an output, and on to an input

        public readonly Cell[] Beside = new Cell[4];   // pipes of the same kind by side, null = none
        public readonly Cell[] Next = new Cell[4];     // only the ones it is joined to
        public bool IsNearInput;     // the closest port is an input
        public Cell Parent;          // the next one on the way to that port
        public Cell Root;            // the first one on that way that has a place in the order. Itself if it has one.
        public Cell Below, Above;    // its neighbours in the order
        public long Place;           // goes up along the order, to compare two cells quickly
        public bool IsCounted;       // has an Order

        public void Reset(Pipe pipe)
        {
            Pipe = pipe;
            Ports = Outputs = Out = MovesIn = MovesOut = PipeSides.None;
            Order = 0f;
            Group = -1;
            IsStart = IsEnd = IsNearInput = IsCounted = false;
            Parent = Root = Below = Above = null;
        }
    }

    public class Group
    {
        public Pipe First;
        public int Tint;    // never the same as a neighbour's of the same kind
    }

    public List<Cell> Cells { get; } = new();
    public List<Group> Groups { get; } = new();

    private readonly List<Cell> spare = new();
    private readonly Dictionary<int, Cell> cellsByID = new();
    private readonly List<Cell> open = new();      // the cells of the current network
    private readonly List<Cell> reached = new();   // the same ones, the closest to a port first
    private readonly Cell first = new(), last = new();   // the ends of the order: all outputs and all inputs
    private int placeCount;

    // The same pipes always give the same result, also when undo put them back in another order
    [NoAutoStaticsCleanup]
    private static readonly Comparison<Cell> ByAge = (a, b) => a.Pipe.InstanceID.CompareTo(b.Pipe.InstanceID);
    [NoAutoStaticsCleanup]
    private static readonly Comparison<Cell> ByPosition = (a, b) =>
    {
        Vector2Int p = a.Pipe.Position, q = b.Pipe.Position;
        return p.y != q.y ? p.y.CompareTo(q.y) : p.x.CompareTo(q.x);
    };

    public void Rebuild(World world)
    {
        spare.AddRange(Cells);
        Cells.Clear();
        cellsByID.Clear();
        foreach (Pipe pipe in world.Pipes.Values)
        {
            Cell cell;
            if (spare.Count == 0) cell = new Cell();
            else
            {
                cell = spare[spare.Count - 1];
                spare.RemoveAt(spare.Count - 1);
            }
            cell.Reset(pipe);
            cellsByID.Add(pipe.InstanceID, cell);
            Cells.Add(cell);
        }
        Cells.Sort(ByAge);

        foreach (Cell cell in Cells)
            for (int i = 0; i < 4; i++)
            {
                PipeSides side = PipeSidesExtensions.Each[i];
                bool isBeside = world.TryGetPipe(cell.Pipe.Position + side.Offset(), out Pipe pipe) &&
                    pipe.Kind == cell.Pipe.Kind;
                cell.Beside[i] = isBeside ? cellsByID[pipe.InstanceID] : null;
                // Both of them know that they are joined. If one ever doesn't, it still counts from both sides.
                bool isJoined = isBeside &&
                    (cell.Pipe.Connections.Has(side) || pipe.Connections.Has(side.Opposite()));
                cell.Next[i] = isJoined ? cell.Beside[i] : null;
            }

        FindPorts(world);

        Groups.Clear();
        foreach (Cell cell in Cells)
        {
            if (cell.Group >= 0) continue;
            FindGroup(cell);
            open.Sort(ByPosition);
            if (!PutInOrder())   // no ports, so nothing goes anywhere
            {
                foreach (Cell still in open) still.Order = still.Pipe.Position.x + still.Pipe.Position.y;
                continue;
            }
            PointArrows();
            Count();
            FindMoving();
        }
    }

    private void FindPorts(World world)
    {
        foreach (Build build in world.BuildInstances.Values)
            for (int i = 0; i < build.Nodes.Length; i++)
            {
                NodeDefinition node = build.Definition.Nodes[i];
                Vector2Int position = build.GetPipeCell(i);
                if (!world.TryGetPipe(position, out Pipe pipe) || pipe.Kind != node.Kind) continue;

                Cell cell = cellsByID[pipe.InstanceID];
                PipeSides side = position.Towards(build.GetNodeCell(i));
                cell.Ports |= side;
                if (node.Direction == NodeDirection.Output)
                {
                    cell.IsStart = true;
                    cell.Outputs |= side;
                }
                else cell.IsEnd = true;
            }
    }

    // All pipes that are joined to this one, and a tint for them
    private void FindGroup(Cell oldest)
    {
        int group = Groups.Count;
        Groups.Add(new Group { First = oldest.Pipe });
        oldest.Group = group;

        open.Clear();
        open.Add(oldest);
        for (int i = 0; i < open.Count; i++)
            foreach (Cell next in open[i].Next)
            {
                if (next == null || next.Group >= 0) continue;
                next.Group = group;
                open.Add(next);
            }
        Groups[group].Tint = PickTint(group);
    }

    // Starts from the first pipe's number, so a network keeps its tint while the player builds elsewhere
    private int PickTint(int group)
    {
        int taken = 0;   // as bits. Neighbours that come later look at this one instead.
        foreach (Cell cell in open)
            foreach (Cell beside in cell.Beside)
                if (beside != null && beside.Group >= 0 && beside.Group != group)
                    taken |= 1 << Groups[beside.Group].Tint;

        int tint = Groups[group].First.InstanceID % Tints;
        for (int tries = 0; tries < Tints && (taken & (1 << tint)) != 0; tries++) tint = (tint + 1) % Tints;
        return tint;
    }

    // Puts the cells of a network in the order from the outputs to the inputs. False if it has no ports.
    //
    // One long way through goes first. Every other cell belongs to the closest port or cell of that way.
    // Then wherever two joined cells hang on different cells of the order, the whole way between those goes in
    // between them. So every cell on it gets a lower and a higher neighbour: an arrow in and an arrow out.
    // When no such place is left, everything else hangs on one single cell of the order. Those are dead ends: they come last, so things spread into them.
    private bool PutInOrder()
    {
        first.Root = first;
        last.Root = last;
        first.Above = last;
        last.Below = first;
        placeCount = 0;
        SpreadPlaces();
        PutMainLine();

        bool hasStart = false;
        reached.Clear();
        foreach (Cell cell in open)
        {
            hasStart |= cell.IsStart;
            cell.IsNearInput = !cell.IsStart;
            if (cell.Root == cell) reached.Add(cell);   // on the main line
            if (cell.Root == cell || (!cell.IsStart && !cell.IsEnd)) continue;
            cell.Root = cell.Parent = cell.IsStart ? first : last;
            if (cell.IsStart && cell.IsEnd)   // the way through is only this cell
            {
                Insert(cell, last.Below);
                cell.Root = cell;
            }
            reached.Add(cell);
        }
        if (reached.Count == 0) return false;

        for (int i = 0; i < reached.Count; i++)
            foreach (Cell next in reached[i].Next)
            {
                if (next == null || next.Root != null) continue;
                next.Root = reached[i].Root;
                next.Parent = reached[i];
                next.IsNearInput = reached[i].IsNearInput;
                reached.Add(next);
            }

        // A cell always comes after its parent here, so it gets its root from there. A cell that got a place is a
        // closer root for what hangs on it, so this goes on until nothing changes. Loops that need a stretch to go
        // against the way of its closest port wait until nothing else is left, which looks tidier.
        for (bool changes = true, anyWay = false; changes || !anyWay;)
        {
            anyWay = !changes;
            changes = false;
            foreach (Cell cell in reached)
            {
                if (cell.Root != cell) cell.Root = cell.Parent.Root;
                foreach (Cell next in cell.Next)
                    if (next != null && next.Root != cell.Root) changes |= Bridge(cell, next, anyWay);
            }
        }

        // Without outputs it is the other way round: things come from the loose ends
        foreach (Cell cell in reached)
            if (cell.Root != cell) Insert(cell, hasStart ? last.Below : first);
        return true;
    }

    // A long way between an output and an input goes first, so a bus with machines all along it has one direction.
    // One end is the port at the far end of the network, the other one the furthest port it can go with.
    private void PutMainLine()
    {
        Cell port = open.Find(cell => cell.IsStart || cell.IsEnd);
        if (port == null) return;
        Cell from = FindFurthest(port, true, true);
        Cell to = FindFurthest(from, from.IsEnd, from.IsStart);
        if (to == null) return;   // only outputs or only inputs

        bool forward = from.IsStart && to.IsEnd;
        for (Cell cell = to; cell != first; cell = cell.Parent)
        {
            Insert(cell, forward ? first : last.Below);
            cell.Root = cell;
        }
    }

    // The output or input furthest away from a cell. Parent is the way back, up to first.
    private Cell FindFurthest(Cell from, bool outputs, bool inputs)
    {
        foreach (Cell cell in open) cell.Parent = null;
        from.Parent = first;
        reached.Clear();
        reached.Add(from);
        Cell furthest = null;
        for (int i = 0; i < reached.Count; i++)
        {
            Cell cell = reached[i];
            if ((outputs && cell.IsStart) || (inputs && cell.IsEnd)) furthest = cell;
            foreach (Cell next in cell.Next)
            {
                if (next == null || next.Parent != null) continue;
                next.Parent = cell;
                reached.Add(next);
            }
        }
        return furthest;
    }

    // Two joined cells that hang on different cells of the order. The half on the lower one goes right after it and
    // the half on the higher one right before it. False if there is nothing to do, or not yet.
    private bool Bridge(Cell a, Cell b, bool anyWay)
    {
        // Things go away from outputs and towards inputs. On one side of the network that only works out if
        // the stretch starts or ends right here.
        bool sameSide = a.IsNearInput == b.IsNearInput;
        if (!anyWay && sameSide && a.Root != a && b.Root != b) return false;

        Cell low = FindRoot(a), high = FindRoot(b);
        if (low == high || (low == a && high == b)) return false;
        if (low.Place > high.Place) (a, b, low, high) = (b, a, high, low);
        if (!anyWay && sameSide && !(a.IsNearInput ? a == low : b == high)) return false;

        for (; a != low; a = a.Parent)
        {
            Insert(a, low);
            a.Root = a;
        }
        for (; b != high; b = b.Parent)
        {
            Insert(b, high.Below);
            b.Root = b;
        }
        return true;
    }

    // Root can be out of date while things get their place
    private static Cell FindRoot(Cell cell)
    {
        while (cell.Root != cell) cell = cell.Parent;
        return cell;
    }

    private void Insert(Cell cell, Cell below)
    {
        if (below.Above.Place - below.Place < 2) SpreadPlaces();
        Cell above = below.Above;
        cell.Below = below;
        cell.Above = above;
        below.Above = above.Below = cell;
        cell.Place = below.Place + (above.Place - below.Place) / 2;
        placeCount++;
    }

    // Makes room between all places. Rarely needed, because there are so many numbers.
    private void SpreadPlaces()
    {
        long step = (1L << 62) / (placeCount + 1), place = 0;
        for (Cell cell = first; cell != last; cell = cell.Above, place += step) cell.Place = place;
        last.Place = place;
    }

    private void PointArrows()
    {
        foreach (Cell cell in open)
            for (int i = 0; i < 4; i++)
                if (cell.Next[i] != null && cell.Next[i].Place > cell.Place)
                    cell.Out |= PipeSidesExtensions.Each[i];
    }

    // The waves in the x-ray view run evenly if the number goes up by 1 with every arrow. That works out unless there
    // is a loop with sides of different lengths. There the number jumps in one spot, but it always goes up.
    private void Count()
    {
        reached.Clear();
        reached.Add(open[0]);
        open[0].IsCounted = true;
        for (int i = 0; i < reached.Count; i++)
            for (int side = 0; side < 4; side++)
            {
                Cell cell = reached[i], next = cell.Next[side];
                if (next == null || next.IsCounted) continue;
                next.IsCounted = true;
                next.Order = cell.Order + (next.Place > cell.Place ? 1f : -1f);
                reached.Add(next);
            }

        for (Cell cell = first.Above; cell != last; cell = cell.Above)
            foreach (Cell next in cell.Next)
                if (next != null && next.Place > cell.Place)
                    next.Order = Mathf.Max(next.Order, cell.Order + 1f);
    }

    // The cells on a way from an output to an input, following the arrows. What is in the others stands still.
    // With only outputs or only inputs it fills up or runs empty, so then everything moves.
    private void FindMoving()
    {
        bool hasStart = false, hasEnd = false;
        foreach (Cell cell in open)
        {
            hasStart |= cell.IsStart;
            hasEnd |= cell.IsEnd;
        }
        foreach (Cell cell in open)
        {
            cell.FromOutput = cell.IsStart || !hasStart;
            cell.ToInput = cell.IsEnd || !hasEnd;
        }
        for (Cell cell = first.Above; cell != last; cell = cell.Above)
            foreach (Cell next in cell.Next)
                if (next != null && next.Place > cell.Place) next.FromOutput |= cell.FromOutput;
        for (Cell cell = last.Below; cell != first; cell = cell.Below)
            foreach (Cell next in cell.Next)
                if (next != null && next.Place > cell.Place) cell.ToInput |= next.ToInput;

        foreach (Cell cell in open)
        {
            if (!cell.FromOutput || !cell.ToInput) continue;
            cell.MovesIn = cell.Outputs;
            cell.MovesOut = cell.Ports & ~cell.Outputs;
            for (int i = 0; i < 4; i++)
            {
                Cell next = cell.Next[i];
                if (next == null || !next.FromOutput || !next.ToInput) continue;
                PipeSides side = PipeSidesExtensions.Each[i];
                if (cell.Out.Has(side)) cell.MovesOut |= side;
                else cell.MovesIn |= side;
            }
        }
    }
}
