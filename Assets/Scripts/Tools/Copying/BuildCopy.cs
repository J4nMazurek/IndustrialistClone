using System.Collections.Generic;
using UnityEngine;

// A copied piece of the factory: buildings, pipes and the wires between them, without what is inside.
// It doesn't point at the originals, so they can be deleted afterwards. Positions count from its bottom-left cell.
// What the player set on a building goes along, in BuildSettings.
public class BuildCopy
{
    public readonly struct CopiedBuild
    {
        public readonly BuildDefinition Definition;
        public readonly int Rotation;
        public readonly Vector2Int Position;
        public readonly BuildSettings Settings;
        public Vector2Int Size => Definition.GetSize(Rotation);

        public CopiedBuild(BuildDefinition definition, int rotation, Vector2Int position, BuildSettings settings)
        {
            Settings = settings;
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

    public readonly struct CopiedWire
    {
        public readonly int From, To;             // indices in Builds
        public readonly int FromPoint, ToPoint;   // see WireEnd

        public CopiedWire(int from, int to, int fromPoint, int toPoint)
        {
            From = from;
            To = to;
            FromPoint = fromPoint;
            ToPoint = toPoint;
        }
    }

    public readonly struct CopiedDataWire
    {
        public readonly int From, To;             // indices in Builds
        public readonly string FromKey, ToKey;    // of the signals

        public CopiedDataWire(int from, int to, string fromKey, string toKey)
        {
            From = from;
            To = to;
            FromKey = fromKey;
            ToKey = toKey;
        }
    }

    public IReadOnlyList<CopiedDataWire> DataWires => dataWires;
    public IReadOnlyList<CopiedBuild> Builds => builds;
    public IReadOnlyList<CopiedPipe> Pipes => pipes;
    public IReadOnlyList<CopiedWire> Wires => wires;
    public Vector2Int Size { get; }
    public Vector2Int Origin { get; }   // the bottom-left cell where it was copied
    public int Turns { get; }           // quarter turns since then, 0 to 3

    private readonly List<CopiedBuild> builds = new();
    private readonly List<CopiedPipe> pipes = new();
    private readonly List<CopiedWire> wires = new();
    private readonly List<CopiedDataWire> dataWires = new();
    private readonly HashSet<Vector2Int> pipeCells = new();
    private readonly List<WireLine> lines = new();   // of its wires

    // The selection must have something in it
    public BuildCopy(World world, IReadOnlyList<Build> selectedBuilds, IReadOnlyList<Pipe> selectedPipes)
    {
        (Vector2Int min, Vector2Int max) = GetBounds(selectedBuilds, selectedPipes);
        Origin = min;
        Size = max - min;

        Dictionary<Build, int> indices = new();
        foreach (Build build in selectedBuilds)
        {
            indices.Add(build, builds.Count);
            builds.Add(new CopiedBuild(build.Definition, build.Rotation, build.Position - Origin, new BuildSettings(build)));
        }
        foreach (Build build in selectedBuilds) CopyWires(build, indices);

        // All cells first, because every pipe looks at the ones around it
        foreach (Pipe pipe in selectedPipes) pipeCells.Add(pipe.Position - Origin);
        foreach (Pipe pipe in selectedPipes) pipes.Add(Copy(world, pipe, indices));
        FindLines();
    }

    // Of the buildings and wires. What the pipes cost depends on what is there already.
    public long GetCost()
    {
        long cost = 0;
        Build[] placed = new Build[builds.Count];
        for (int i = 0; i < placed.Length; i++)
        {
            placed[i] = Build.NotInWorld(builds[i].Definition, builds[i].Position, builds[i].Rotation);
            cost += builds[i].Definition.Price + builds[i].Settings.Price;
        }
        foreach (CopiedWire wire in wires)
            cost += Costs.OfWire(new WireEnd(placed[wire.From], wire.FromPoint), new WireEnd(placed[wire.To], wire.ToPoint));
        foreach (CopiedDataWire wire in dataWires) cost += Costs.OfDataWire(placed[wire.From], placed[wire.To]);
        return cost;
    }

    // max is just outside the top-right cell
    private static (Vector2Int min, Vector2Int max) GetBounds(IReadOnlyList<Build> builds, IReadOnlyList<Pipe> pipes)
    {
        Vector2Int min = new(int.MaxValue, int.MaxValue);
        Vector2Int max = new(int.MinValue, int.MinValue);
        foreach (Build build in builds) Include(build.Position, build.Size);
        foreach (Pipe pipe in pipes) Include(pipe.Position, Vector2Int.one);
        return (min, max);

        void Include(Vector2Int position, Vector2Int size)
        {
            min = Vector2Int.Min(min, position);
            max = Vector2Int.Max(max, position + size);
        }
    }

    // Only wires to other copied buildings, and every wire once
    private void CopyWires(Build build, Dictionary<Build, int> indices)
    {
        foreach (Wire wire in build.Wires)
            if (wire.From == build && indices.TryGetValue(wire.To, out int other))
                wires.Add(new CopiedWire(indices[build], other, wire.Start.Point, wire.End.Point));
        foreach (DataWire wire in build.DataWires)
            if (wire.From.Build == build && indices.TryGetValue(wire.To.Build, out int target))
                dataWires.Add(new CopiedDataWire(indices[build], target, wire.From.Key, wire.To.Key));
    }

    private CopiedPipe Copy(World world, Pipe pipe, Dictionary<Build, int> copiedBuilds)
    {
        PipeSides connections = PipeSides.None;
        PipeSides ports = PipeSides.None;
        PipeSides open = PipeSides.None;
        PipeSides portSides = world.GetPortSides(pipe.Position, pipe.Kind);

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int next = pipe.Position + side.Offset();
            if (pipe.Connections.Has(side))
            {
                if (HasPipeAt(next - Origin)) connections |= side;
                else open |= side;
            }
            else if (portSides.Has(side))
            {
                if (world.TryGetBuild(next, out Build build) && copiedBuilds.ContainsKey(build)) ports |= side;
                else open |= side;
            }
        }
        if (open == PipeSides.None) open = world.GetStraightExit(pipe.Position, pipe.Kind);
        return new CopiedPipe(pipe.Definition, pipe.Position - Origin, connections, ports, open);
    }

    // The same copy, turned a quarter clockwise
    public BuildCopy Rotate() => new(this);

    private BuildCopy(BuildCopy unturned)
    {
        Origin = unturned.Origin;
        Turns = (unturned.Turns + 1) % 4;
        Size = new Vector2Int(unturned.Size.y, unturned.Size.x);

        foreach (CopiedBuild build in unturned.builds)
            builds.Add(new CopiedBuild(build.Definition, (build.Rotation + 1) % 4, Turn(build.Position, build.Size),
                build.Settings));
        foreach (CopiedPipe pipe in unturned.pipes)
        {
            Vector2Int position = Turn(pipe.Position, Vector2Int.one);
            pipeCells.Add(position);
            pipes.Add(new CopiedPipe(pipe.Definition, position,
                pipe.Connections.Rotate(1), pipe.Ports.Rotate(1), pipe.Open.Rotate(1)));
        }
        wires.AddRange(unturned.wires);
        dataWires.AddRange(unturned.dataWires);
        FindLines();

        // The bottom-left cell after the turn used to be the bottom-right one
        Vector2Int Turn(Vector2Int position, Vector2Int size)
        {
            Vector2Int bottomRight = new(position.x + size.x - 1, position.y);
            return GridMath.ToWorldCell(bottomRight, unturned.Size, 1, Vector2Int.zero);
        }
    }

    private void FindLines()
    {
        if (wires.Count == 0) return;
        Build[] places = builds.ConvertAll(build => Build.NotInWorld(build.Definition, build.Position, build.Rotation)).ToArray();
        foreach (CopiedWire wire in wires)
            lines.Add(WireLine.Between(new WireEnd(places[wire.From], wire.FromPoint), new WireEnd(places[wire.To], wire.ToPoint)));
    }

    // Its wires when it is placed with its bottom-left cell here. Clears the list first.
    public void GetWireLines(Vector2Int origin, List<WireLine> result)
    {
        result.Clear();
        Vector3 offset = new(origin.x, 0f, origin.y);
        foreach (WireLine line in lines) result.Add(line.MovedBy(offset));
    }

    public bool HasPipeAt(Vector2Int cell) => pipeCells.Contains(cell);
}
