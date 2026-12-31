using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

// Works out what belongs together in the pipes and which way things go through them, for the x-ray view.
// The game itself doesn't need this, because joined pipes share their contents. It only looks at the pipes
// and the machine ports, never at what is inside (that is PipeContents), so arrows don't flicker.
public class PipeArrows
{
    public const int Tints = 4;

    // The pipes of one PipeNetwork
    public class Group
    {
        public Pipe Oldest;
        public int Tint;    // neighbours of the same kind get different ones
    }

    public List<PipeCell> Cells { get; } = new();   // the oldest pipe first
    public List<Group> Groups { get; } = new();

    private readonly Dictionary<Pipe, PipeCell> cellsByPipe = new();
    private readonly List<PipeCell> members = new();   // of the current group
    private readonly List<PipeCell> counted = new();
    private readonly PipeOrder order = new();

    // The same pipes always give the same result, also when undo put them back in another order
    [NoAutoStaticsCleanup]
    private static readonly Comparison<PipeCell> ByAge = (a, b) =>
    {
        // The pipes of a junction share its ID. The lower line first, so the upper one is drawn over it.
        if (a.Pipe.InstanceID != b.Pipe.InstanceID) return a.Pipe.InstanceID.CompareTo(b.Pipe.InstanceID);
        return a.Pipe.Level != b.Pipe.Level ? a.Pipe.Level.CompareTo(b.Pipe.Level) : ByPosition(a, b);
    };
    [NoAutoStaticsCleanup]
    private static readonly Comparison<PipeCell> ByPosition = (a, b) =>
    {
        Vector2Int p = a.Pipe.Position, q = b.Pipe.Position;
        if (p != q) return p.y != q.y ? p.y.CompareTo(q.y) : p.x.CompareTo(q.x);
        return a.Pipe.Level.CompareTo(b.Pipe.Level);
    };

    public bool TryGetCell(Pipe pipe, out PipeCell cell) => cellsByPipe.TryGetValue(pipe, out cell);

    // False if nothing about the pipes changed. Groups that are still the same keep their arrows,
    // because working those out takes the longest.
    public bool Rebuild(World world)
    {
        bool hasChanged = RemoveOldCells(world) | AddNewCells(world);
        FindPorts(world);
        foreach (PipeCell cell in Cells) hasChanged |= cell.UpdateJoints();
        if (!hasChanged) return false;

        Groups.Clear();
        foreach (PipeCell cell in Cells) cell.Group = -1;
        foreach (PipeCell cell in Cells)
            if (cell.Group < 0) AddGroup(cell);
        return true;
    }

    private bool RemoveOldCells(World world)
    {
        int kept = 0;
        for (int i = 0; i < Cells.Count; i++)
        {
            PipeCell cell = Cells[i];
            if (world.Contains(cell.Pipe))
            {
                Cells[kept++] = cell;
                continue;
            }
            cellsByPipe.Remove(cell.Pipe);
            for (int side = 0; side < 4; side++)
                if (cell.Beside[side] != null) cell.Beside[side].Beside[(side + 2) % 4] = null;
        }
        if (kept == Cells.Count) return false;
        Cells.RemoveRange(kept, Cells.Count - kept);
        return true;
    }

    private bool AddNewCells(World world)
    {
        int oldCount = Cells.Count;
        foreach (Pipe pipe in world.GetAllPipes())
        {
            if (cellsByPipe.ContainsKey(pipe)) continue;
            PipeCell cell = new(pipe);
            cellsByPipe.Add(pipe, cell);
            Cells.Add(cell);
            for (int i = 0; i < 4; i++)
            {
                PipeSides side = PipeSidesExtensions.Each[i];
                if (pipe.IsInBuild && !pipe.Connections.Has(side))
                {
                    if (TryGetCell(world, pipe.Position, side.Opposite(), pipe.Kind, out PipeCell other))
                    {
                        cell.Crossing[i] = other;
                        foreach (PipeSides own in PipeSidesExtensions.Each)
                            if (pipe.Connections.Has(own)) other.Crossing[Array.IndexOf(PipeSidesExtensions.Each, own)] = cell;
                    }
                    continue;
                }
                if (!TryGetCell(world, pipe.Position + side.Offset(), side, pipe.Kind, out PipeCell next)) continue;
                cell.Beside[i] = next;
                next.Beside[(i + 2) % 4] = cell;
            }
        }
        if (Cells.Count == oldCount) return false;
        Cells.Sort(ByAge);
        return true;
    }

    // The one that is reached by going into this position in that direction
    private bool TryGetCell(World world, Vector2Int position, PipeSides direction, ResourceKind kind, out PipeCell cell)
    {
        cell = null;
        return world.TryGetPipe(position, direction, out Pipe pipe) && pipe.Kind == kind &&
            cellsByPipe.TryGetValue(pipe, out cell);
    }

    private void FindPorts(World world)
    {
        foreach (PipeCell cell in Cells)
        {
            cell.Ports = cell.Outputs = PipeSides.None;
            cell.HasOutput = cell.HasInput = false;
        }
        foreach (Build build in world.Builds.Values)
            for (int i = 0; i < build.Nodes.Length; i++)
            {
                NodeDefinition node = build.Definition.Nodes[i];
                if (node.Direction == NodeDirection.Through) continue;
                if (build.Fixture != null)   // it stands at the end of its own pipes
                {
                    if (!cellsByPipe.TryGetValue(build.Fixture.GetEnd(i), out PipeCell end)) continue;
                    if (node.Direction == NodeDirection.Output) end.HasOutput = true;
                    else end.HasInput = true;
                    continue;
                }

                Vector2Int position = build.GetPipeCell(i);
                PipeSides side = position.Towards(build.GetNodeCell(i));
                if (!TryGetCell(world, position, side.Opposite(), node.Kind, out PipeCell cell)) continue;

                cell.Ports |= side;
                if (node.Direction == NodeDirection.Output)
                {
                    cell.HasOutput = true;
                    cell.Outputs |= side;
                }
                else cell.HasInput = true;
            }
    }

    // Everything that is joined to this pipe
    private void AddGroup(PipeCell oldest)
    {
        int index = Groups.Count;
        Group group = new() { Oldest = oldest.Pipe };
        Groups.Add(group);

        bool hasChanged = false;
        members.Clear();
        members.Add(oldest);
        oldest.Group = index;
        for (int i = 0; i < members.Count; i++)
        {
            hasChanged |= members[i].HasChanged;
            foreach (PipeCell next in members[i].Joined)
            {
                if (next == null || next.Group >= 0) continue;
                next.Group = index;
                members.Add(next);
            }
        }
        group.Tint = PickTint(index);
        if (hasChanged) FindWay();
    }

    // Starts from the oldest pipe's number, so a network keeps its tint while the player builds elsewhere
    private int PickTint(int group)
    {
        int taken = 0;   // as bits. Neighbours that come later look at this one instead.
        foreach (PipeCell cell in members)
        {
            foreach (PipeCell beside in cell.Beside) AddTaken(beside);
            foreach (PipeCell crossing in cell.Crossing) AddTaken(crossing);
        }

        int tint = Groups[group].Oldest.InstanceID % Tints;
        for (int tries = 0; tries < Tints && (taken & (1 << tint)) != 0; tries++) tint = (tint + 1) % Tints;
        return tint;

        void AddTaken(PipeCell other)
        {
            if (other != null && other.Group >= 0 && other.Group != group) taken |= 1 << Groups[other.Group].Tint;
        }
    }

    private void FindWay()
    {
        foreach (PipeCell cell in members)
        {
            cell.ArrowsOut = cell.MovesIn = cell.MovesOut = PipeSides.None;
            cell.Step = 0f;
            cell.HasStep = false;
        }
        members.Sort(ByPosition);
        if (!order.TryOrder(members))   // no ports, so nothing goes anywhere
        {
            foreach (PipeCell cell in members) cell.Step = cell.Pipe.Position.x + cell.Pipe.Position.y;
            return;
        }

        foreach (PipeCell cell in members)
            for (int i = 0; i < 4; i++)
                if (cell.Joined[i] != null && cell.PointsTo(cell.Joined[i]))
                    cell.ArrowsOut |= PipeSidesExtensions.Each[i];
        CountSteps();
        FindMoving();
    }

    // What moves in the x-ray view runs evenly if the number goes up by 1 with every arrow. That works out unless
    // there is a loop with sides of different lengths. There it jumps in one spot, but it always goes up.
    private void CountSteps()
    {
        counted.Clear();
        counted.Add(members[0]);
        members[0].HasStep = true;
        for (int i = 0; i < counted.Count; i++)
        {
            PipeCell cell = counted[i];
            foreach (PipeCell next in cell.Joined)
            {
                if (next == null || next.HasStep) continue;
                next.HasStep = true;
                next.Step = cell.Step + (cell.PointsTo(next) ? 1f : -1f);
                counted.Add(next);
            }
        }

        for (PipeCell cell = order.First.Next; cell != order.Last; cell = cell.Next)
            foreach (PipeCell next in cell.Joined)
                if (next != null && cell.PointsTo(next)) next.Step = Mathf.Max(next.Step, cell.Step + 1f);
    }

    // The cells on a way from an output to an input, following the arrows. What is in the others stands still.
    // With only outputs or only inputs it fills up or runs empty, so then everything moves.
    private void FindMoving()
    {
        bool hasOutput = false, hasInput = false;
        foreach (PipeCell cell in members)
        {
            hasOutput |= cell.HasOutput;
            hasInput |= cell.HasInput;
        }
        foreach (PipeCell cell in members)
        {
            cell.IsAfterOutput = cell.HasOutput || !hasOutput;
            cell.IsBeforeInput = cell.HasInput || !hasInput;
        }
        for (PipeCell cell = order.First.Next; cell != order.Last; cell = cell.Next)
            foreach (PipeCell next in cell.Joined)
                if (next != null && cell.PointsTo(next)) next.IsAfterOutput |= cell.IsAfterOutput;
        for (PipeCell cell = order.Last.Previous; cell != order.First; cell = cell.Previous)
            foreach (PipeCell next in cell.Joined)
                if (next != null && cell.PointsTo(next)) cell.IsBeforeInput |= next.IsBeforeInput;

        foreach (PipeCell cell in members)
        {
            if (!cell.IsAfterOutput || !cell.IsBeforeInput) continue;
            cell.MovesIn = cell.Outputs;
            cell.MovesOut = cell.Ports & ~cell.Outputs;
            for (int i = 0; i < 4; i++)
            {
                PipeCell next = cell.Joined[i];
                if (next == null || !next.IsAfterOutput || !next.IsBeforeInput) continue;
                PipeSides side = PipeSidesExtensions.Each[i];
                if (cell.ArrowsOut.Has(side)) cell.MovesOut |= side;
                else cell.MovesIn |= side;
            }
        }
    }
}
