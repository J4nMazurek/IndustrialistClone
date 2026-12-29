using System.Collections.Generic;
using UnityEngine;

// A copied piece of the factory: buildings, pipes and the wires between them, without what is inside.
// It doesn't point at the originals, so they can be deleted afterwards. Positions count from its bottom-left cell.
// Once players can pick a recipe themselves, that choice belongs in CopiedBuild too.
public class BuildCopy
{
    public readonly struct CopiedBuild
    {
        public readonly BuildDefinition Definition;
        public readonly int Rotation;
        public readonly Vector2Int Position;
        public Vector2Int Size => Definition.GetSize(Rotation);

        public CopiedBuild(BuildDefinition definition, int rotation, Vector2Int position)
        {
            Definition = definition;
            Rotation = rotation;
            Position = position;
        }
    }

    public readonly struct CopiedPipe
    {
        public readonly PipeDefinition Definition;
        public readonly Vector2Int Position;
        public readonly PipeSides Connections;   // to pipes that are copied too
        public readonly PipeSides Ports;         // sides with a port of a copied machine
        public readonly PipeSides Open;          // where it was cut off or just ended, so it can join what is there

        public CopiedPipe(PipeDefinition definition, Vector2Int position,
            PipeSides connections, PipeSides ports, PipeSides open)
        {
            Definition = definition;
            Position = position;
            Connections = connections;
            Ports = ports;
            Open = open;
        }
    }

    private readonly struct CopiedWire
    {
        public readonly int A, B;   // indices in Builds
        public readonly Voltage AtA, AtB;

        public CopiedWire(int a, int b, Voltage atA, Voltage atB)
        {
            A = a;
            B = b;
            AtA = atA;
            AtB = atB;
        }
    }

    public IReadOnlyList<CopiedBuild> Builds => builds;
    public IReadOnlyList<CopiedPipe> Pipes => pipes;
    public int WireCount => wires.Count;
    public Vector2Int Size { get; }
    public Vector2Int Origin { get; }   // where it was copied
    public int Turns { get; }           // quarter turns since then, 0 to 3

    private readonly List<CopiedBuild> builds = new();
    private readonly List<CopiedPipe> pipes = new();
    private readonly List<CopiedWire> wires = new();
    private readonly HashSet<Vector2Int> pipeCells = new();
    private readonly List<(Vector3 from, Vector3 to)> strands = new();

    // The selection must have something in it
    public BuildCopy(World world, IReadOnlyList<Build> selected, IReadOnlyList<Pipe> selectedPipes)
    {
        Vector2Int min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
        Dictionary<Build, int> indices = new();
        foreach (Build build in selected)
        {
            min = Vector2Int.Min(min, build.Position);
            max = Vector2Int.Max(max, build.Position + build.Size);
            indices.Add(build, indices.Count);
        }
        foreach (Pipe pipe in selectedPipes)
        {
            min = Vector2Int.Min(min, pipe.Position);
            max = Vector2Int.Max(max, pipe.Position + Vector2Int.one);
        }
        Origin = min;
        Size = max - min;

        foreach (Build build in selected)
        {
            builds.Add(new CopiedBuild(build.Definition, build.Rotation, build.Position - min));
            foreach (Wire wire in build.Wires)
                if (wire.A == build && indices.TryGetValue(wire.B, out int other))
                    wires.Add(new CopiedWire(indices[build], other, wire.VoltageA, wire.VoltageB));
        }

        foreach (Pipe pipe in selectedPipes) pipeCells.Add(pipe.Position - min);
        foreach (Pipe pipe in selectedPipes) pipes.Add(Copy(world, pipe, indices));
        FindStrands();
    }

    private CopiedPipe Copy(World world, Pipe pipe, Dictionary<Build, int> copied)
    {
        PipeSides connections = PipeSides.None, ports = PipeSides.None, open = PipeSides.None;
        PipeSides portSides = world.GetPortSides(pipe.Position, pipe.Kind);

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = pipe.Position + side.Offset();
            if (pipe.Connections.Has(side))
            {
                if (pipeCells.Contains(next - Origin)) connections |= side;
                else open |= side;
            }
            else if (portSides.Has(side))
            {
                if (world.TryGetBuild(next, out Build build) && copied.ContainsKey(build)) ports |= side;
                else open |= side;
            }
        }
        if (open == PipeSides.None) open = world.GetStraightExit(pipe.Position, pipe.Kind);
        return new CopiedPipe(pipe.Definition, pipe.Position - Origin, connections, ports, open);
    }

    // The same copy, turned a quarter clockwise
    public BuildCopy Rotate() => new(this);

    private BuildCopy(BuildCopy other)
    {
        Origin = other.Origin;
        Turns = (other.Turns + 1) % 4;
        Size = new Vector2Int(other.Size.y, other.Size.x);

        foreach (CopiedBuild build in other.builds)
            builds.Add(new CopiedBuild(build.Definition, (build.Rotation + 1) % 4, Turn(build.Position, build.Size)));
        foreach (CopiedPipe pipe in other.pipes)
        {
            Vector2Int position = Turn(pipe.Position, Vector2Int.one);
            pipes.Add(new CopiedPipe(pipe.Definition, position,
                pipe.Connections.Rotate(1), pipe.Ports.Rotate(1), pipe.Open.Rotate(1)));
            pipeCells.Add(position);
        }
        wires.AddRange(other.wires);
        FindStrands();

        // The bottom-left cell after the turn used to be the bottom-right one
        Vector2Int Turn(Vector2Int position, Vector2Int size) => new(position.y, other.Size.x - position.x - size.x);
    }

    private void FindStrands()
    {
        foreach (CopiedWire wire in wires)
            strands.AddRange(Wire.GetStrands(GetPoints(wire.A, wire.AtA), GetPoints(wire.B, wire.AtB)));

        List<Vector3> GetPoints(int index, Voltage voltage) =>
            builds[index].Definition.GetWirePoints(voltage, builds[index].Rotation, builds[index].Position);
    }

    // The ends of its wires when it is placed with its bottom-left cell here. Clears the list first.
    public void GetStrands(Vector2Int origin, List<(Vector3 from, Vector3 to)> result)
    {
        result.Clear();
        Vector3 offset = new(origin.x, 0f, origin.y);
        foreach ((Vector3 from, Vector3 to) in strands) result.Add((from + offset, to + offset));
    }

    // Which two buildings each wire joins
    public (int a, int b) GetWire(int index) => (wires[index].A, wires[index].B);

    // Works out what would happen with its bottom-left cell here, without changing anything.
    // Things in ignored count as gone, for moving something onto a part of its old place.
    public void Plan(World world, Vector2Int origin, HashSet<int> ignored, PastePlan plan)
    {
        plan.Clear();
        foreach (CopiedBuild build in builds)
            plan.Add(plan.Builds, IsFree(world, origin + build.Position, build.Size, ignored));

        bool changes = builds.Count > 0;
        foreach (CopiedPipe pipe in pipes)
        {
            Vector2Int cell = origin + pipe.Position;
            // On top of a pipe of the same kind they become one, like when drawing over it
            bool hasPipe = TryGetPipe(world, cell, ignored, out Pipe under);
            bool fits = hasPipe ? under.Kind == pipe.Definition.Kind : IsFree(world, cell, Vector2Int.one, ignored);
            plan.Add(plan.Pipes, fits);
            if (!fits) continue;

            PlannedPipe planned = new(pipe.Definition, pipe.Connections);
            if (hasPipe)
                planned = new PlannedPipe(under.CanUpgradeTo(pipe.Definition) ? pipe.Definition : under.Definition,
                    pipe.Connections | under.Connections);
            changes |= !hasPipe || planned.Definition != under.Definition || planned.Connections != under.Connections;
            plan.Cells[cell] = planned;
        }

        foreach (CopiedPipe pipe in pipes)
        {
            Vector2Int cell = origin + pipe.Position;
            if (!plan.Cells.ContainsKey(cell)) continue;
            foreach (PipeSides side in PipeSidesExtensions.Each)
            {
                Vector2Int next = cell + side.Offset();
                if (pipeCells.Contains(next - origin) || !TryGetPipe(world, next, ignored, out Pipe other) ||
                    other.Kind != pipe.Definition.Kind) continue;
                // One of the two has to point at the other, the same as when drawing
                if (!pipe.Open.Has(side) && (!world.IsFree(cell) ||
                    world.GetStraightExit(next, other.Kind) != side.Opposite())) continue;
                if (!plan.Cells.TryGetValue(next, out PlannedPipe joined))
                    joined = new PlannedPipe(other.Definition, other.Connections);
                changes |= !joined.Connections.Has(side.Opposite());
                plan.Cells[cell] = plan.Cells[cell].With(side);
                plan.Cells[next] = joined.With(side.Opposite());
            }
        }

        if (!changes) plan.RefusePipes();   // exactly these pipes are here already
    }

    private static bool IsFree(World world, Vector2Int position, Vector2Int size, HashSet<int> ignored)
    {
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
            {
                int instanceID = world.Buildings[position.x + x, position.y + y];
                if (instanceID != 0 && (ignored == null || !ignored.Contains(instanceID))) return false;
            }
        return true;
    }

    private static bool TryGetPipe(World world, Vector2Int cell, HashSet<int> ignored, out Pipe pipe) =>
        world.TryGetPipe(cell, out pipe) && (ignored == null || !ignored.Contains(pipe.InstanceID));
}

// What pasting in one spot would do. Reused, because it is worked out for every cell the cursor moves.
public class PastePlan
{
    public List<bool> Builds { get; } = new();   // whether each one fits, same order as in the copy
    public List<bool> Pipes { get; } = new();
    public Dictionary<Vector2Int, PlannedPipe> Cells { get; } = new();   // for WorldController.PlacePipes
    public int Blocked { get; private set; }
    public bool Fits => Blocked == 0;

    public void Clear()
    {
        Builds.Clear();
        Pipes.Clear();
        Cells.Clear();
        Blocked = 0;
    }

    public void Add(List<bool> list, bool fits)
    {
        list.Add(fits);
        if (!fits) Blocked++;
    }

    public void RefusePipes()
    {
        for (int i = 0; i < Pipes.Count; i++) Pipes[i] = false;
        Blocked = Pipes.Count;
    }
}
