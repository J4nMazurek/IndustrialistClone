using System;
using System.Collections.Generic;
using UnityEngine;

// What BuildTool is about to place: one building, or a row of them from the pressed spot to the cursor.
// Buildings stand side by side. Poles stand as far apart as their wires reach.
public class BuildRow
{
    // A row that ends within a quarter of a wire from the last pole gets no pole there, it would add nothing
    private const int ShortestStepPart = 4;

    public BuildDefinition Definition { get; set; }
    public int Rotation { get; set; }          // quarter turns
    public Vector2Int Start { get; set; }      // bottom-left cell of the first one
    public Vector2Int Pull { get; set; }       // how many cells it was dragged, along one axis
    public bool IsChained { get; set; }        // shift is held, so batteries get wires between them

    // A line of poles can run from and to something that is there already
    public Build Source { get; set; }
    public Build Target { get; set; }
    public Build LastPlaced { get; set; }      // shift wires the next one to it

    // Power goes from the end of the row to its start, because it starts at a machine or ends at a generator
    public bool IsBackwards { get; private set; }

    public IReadOnlyList<Vector2Int> Origins => origins;   // bottom-left cells, worked out by Fill

    // Fixtures in a row can be for different pipes, all other buildings are the same
    public BuildDefinition GetDefinition(Vector2Int origin) => Definition.IsFixture ? Fixtures.Get(origin) : Definition;
    public FixturePlan Fixtures { get; } = new();

    public bool IsLongest => origins.Count == longest;
    public bool IsPole => Definition.Power.Role == PowerRole.Pole;
    // Two of them can be wired together. Generators and machines can't.
    public bool CanChain => Definition.Power.CanPassOn && Definition.Power.Points.Length > 0;
    public bool IsWiredTogether => IsPole || (IsChained && CanChain);
    public Vector2Int Size => Definition.GetSize(Rotation);

    private readonly List<Vector2Int> origins = new();
    private World world;
    private int longest;
    private Vector2Int direction;
    private int size;          // of one building, along the row

    // The rotation stays, so the next building starts out turned the same way
    public void Forget()
    {
        Source = null;
        Target = null;
        LastPlaced = null;
    }

    // What the first one of the row gets a wire to, if anything
    public Build FindFirstLink(World world)
    {
        bool isLastGone = LastPlaced != null && !world.Builds.ContainsKey(LastPlaced.InstanceID);
        if (isLastGone) LastPlaced = null;
        if (Source != null && Pull != Vector2Int.zero) return Source;
        return IsChained && CanChain ? LastPlaced : null;
    }

    // Poles stand across the row, so their wires hang side by side
    public void TurnAcross()
    {
        if (Definition.Power.NodeCount > 1 && Size.x == Size.y) Rotation = Pull.x != 0 ? 1 : 0;
    }

    public void Fill(World world, int longest)
    {
        this.world = world;
        this.longest = longest;
        origins.Clear();

        int axis = Pull.x != 0 ? 0 : 1;
        int cells = Mathf.Abs(Pull[axis]);
        size = Size[axis];
        direction = new Vector2Int(Math.Sign(Pull.x), Math.Sign(Pull.y));
        IsBackwards = FindDirection();

        if (!IsPole)
        {
            AddSideBySide(cells);
            Fixtures.Clear();
            if (!Definition.IsFixture) return;
            foreach (Vector2Int origin in origins) Fixtures.Add(Definition, Rotation, origin);
            Fixtures.Fit(world);
            return;
        }
        if (cells > 0) AddPoles(cells);
        // Without any poles it can still be just a wire between the source and the target
        bool isOnlyWire = cells > 0 && Target != null;
        if (origins.Count == 0 && !isOnlyWire) origins.Add(Start);
    }

    private bool FindDirection()
    {
        if (Pull == Vector2Int.zero || (Source == null && Target == null)) return false;
        Build pole = Build.NotInWorld(Definition, Start, Rotation);
        return WireRules.IsBackwards(Source ?? pole, pole) || WireRules.IsBackwards(pole, Target ?? pole);
    }

    private void AddSideBySide(int cells)
    {
        // The next one shows up once the cursor is over half of it
        int count = Mathf.Min(1 + (cells + size / 2) / size, longest);
        for (int i = 0; i < count; i++) origins.Add(Start + direction * (size * i));
    }

    // The last one stands at the cursor. Stops as soon as a wire can reach the target.
    private void AddPoles(int cells)
    {
        int step = Mathf.Max(size, Mathf.FloorToInt(Definition.Power.Reach - 0.01f));   // rather a bit less than too far
        int last = 0;
        Build previous = Source ?? AddPole(0);

        while (origins.Count < longest)
        {
            if (Target != null && WireRules.CanConnect(previous, Target)) return;

            int left = cells - last;
            int leastLeft = origins.Count == 0 ? size : Mathf.Max(size, step / ShortestStepPart);
            if (left < leastLeft) return;

            last = FindNextPole(previous, last + size, last + Mathf.Min(step, left));
            previous = AddPole(last);
        }
    }

    private Build AddPole(int distance)
    {
        Vector2Int origin = Start + direction * distance;
        origins.Add(origin);
        return Build.NotInWorld(Definition, origin, Rotation);
    }

    // As far as possible. A pole that would stand in something moves back towards the one before.
    private int FindNextPole(Build previous, int closest, int furthest)
    {
        for (int distance = furthest; distance >= closest; distance--)
            if (FitsAt(previous, distance)) return distance;
        return furthest;   // no room at all, so show where it is blocked
    }

    private bool FitsAt(Build previous, int distance)
    {
        Vector2Int origin = Start + direction * distance;
        return world.CanPlace(Definition, Rotation, origin) &&
            WireRules.CanConnect(previous, Build.NotInWorld(Definition, origin, Rotation));
    }
}
