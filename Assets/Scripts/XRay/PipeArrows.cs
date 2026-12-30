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

    private readonly Dictionary<int, PipeCell> cellsByID = new();
    private readonly List<PipeCell> members = new();   // of the current group
    private readonly List<PipeCell> counted = new();
    private readonly PipeOrder order = new();

    // The same pipes always give the same result, also when undo put them back in another order
    [NoAutoStaticsCleanup]
    private static readonly Comparison<PipeCell> ByAge = (a, b) => a.Pipe.InstanceID.CompareTo(b.Pipe.InstanceID);
    [NoAutoStaticsCleanup]
    private static readonly Comparison<PipeCell> ByPosition = (a, b) =>
    {
        Vector2Int p = a.Pipe.Position, q = b.Pipe.Position;
        return p.y != q.y ? p.y.CompareTo(q.y) : p.x.CompareTo(q.x);
    };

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
            if (world.Pipes.ContainsKey(cell.Pipe.InstanceID))
            {
                Cells[kept++] = cell;
                continue;
            }
            cellsByID.Remove(cell.Pipe.InstanceID);
            for (int side = 0; side < 4; side++)
                if (cell.Beside[side] != null) cell.Beside[side].Beside[(side + 2) % 4] = null;
        }
        if (kept == Cells.Count) return false;
        Cells.RemoveRange(kept, Cells.Count - kept);
        return true;
    }

    private bool AddNewCells(World world)
    {
        if (Cells.Count == world.Pipes.Count) return false;   // the old ones are gone already
        foreach (Pipe pipe in world.Pipes.Values)
        {
            if (cellsByID.ContainsKey(pipe.InstanceID)) continue;
            PipeCell cell = new(pipe);
            cellsByID.Add(pipe.InstanceID, cell);
            Cells.Add(cell);
            for (int i = 0; i < 4; i++)
            {
                Vector2Int position = pipe.Position + PipeSidesExtensions.Each[i].Offset();
                if (!TryGetCell(world, position, pipe.Kind, out PipeCell next)) continue;
                cell.Beside[i] = next;
                next.Beside[(i + 2) % 4] = cell;
            }
        }
        Cells.Sort(ByAge);
        return true;
    }

    private bool TryGetCell(World world, Vector2Int position, ResourceKind kind, out PipeCell cell) =>
        cellsByID.TryGetValue(world.Cells[position.x, position.y], out cell) && cell.Pipe.Kind == kind;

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
                Vector2Int position = build.GetPipeCell(i);
                if (!TryGetCell(world, position, node.Kind, out PipeCell cell)) continue;

                PipeSides side = position.Towards(build.GetNodeCell(i));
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
            foreach (PipeCell beside in cell.Beside)
                if (beside != null && beside.Group >= 0 && beside.Group != group)
                    taken |= 1 << Groups[beside.Group].Tint;

        int tint = Groups[group].Oldest.InstanceID % Tints;
        for (int tries = 0; tries < Tints && (taken & (1 << tint)) != 0; tries++) tint = (tint + 1) % Tints;
        return tint;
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
