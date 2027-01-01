using System.Collections.Generic;
using UnityEngine;

// Shows a BuildRow: ghosts, nodes, wires and the reach of the last pole. Also says what a click does with it.
public class BuildRowPreview
{
    private readonly List<Ghost> ghosts = new();
    private readonly List<BuildGuide> guides = new();
    private readonly List<WireLine> wires = new();
    private readonly List<WireArrows> arrows = new();
    private readonly List<(WireEnd a, WireEnd b)> pairs = new();
    private bool isBackwards;
    private Voltage voltage;
    private WireProblem problem;   // of the last wire that was tried
    private int blocked;
    private int tooExpensive;

    public long Cost { get; private set; }   // of everything in the row that can be placed
    private bool isWrongMode;      // a sandbox building, and the player went back to Normal
    private bool slowsDown;        // a junction or fixture that is slower than the pipes it joins

    public void Show(BuildRow row, World world, PlacementPreview preview, XRayView xray)
    {
        ghosts.Clear();
        guides.Clear();
        wires.Clear();
        arrows.Clear();
        isBackwards = row.IsBackwards;
        voltage = Voltage.Normal;
        problem = WireProblem.None;
        blocked = 0;
        tooExpensive = 0;
        Cost = 0;
        slowsDown = false;
        isWrongMode = IsWrongMode(row, world);

        foreach (Vector2Int origin in row.Origins)
        {
            BuildDefinition definition = row.GetDefinition(origin);
            bool fits = world.CanPlace(definition, row.Rotation, origin) && !IsWrongMode(row, world);
            if (!fits) blocked++;
            else if (world.Wallet.CanPay(Cost + definition.Price)) Cost += definition.Price;
            else
            {
                fits = false;
                tooExpensive++;
            }
            if (definition.HasInnerPipes)
                slowsDown |= Build.NotInWorld(definition, origin, row.Rotation).InnerPipes.SlowsDown(world);
            ghosts.Add(Ghost.Of(definition, row.Rotation, origin, fits)
                .WithCaps(world, definition, row.Rotation, origin, row.Fixtures));
            guides.Add(new BuildGuide(definition, row.Rotation, origin));
        }
        if (tooExpensive > 0 && Cost == 0) Cost = row.Definition.Price;   // so the player sees what is missing
        Build last = row.CanChain ? AddWires(row, world) : null;

        preview.ShowGhosts(ghosts);
        xray.ShowGuides(guides);
        preview.ShowWire(wires, voltage, row.Origins.Count > 1 || problem == WireProblem.None);
        xray.ShowDirections(arrows);
        float taskReach = row.Definition.Task != null ? row.Definition.Task.ShownReach : 0f;
        if (row.IsPole && last != null) preview.ShowReach(last.GetWireCenter(voltage), row.Definition.Power.Reach);
        else if (taskReach > 0f && row.Origins.Count > 0)
            preview.ShowReach(GridMath.GetCenter(row.Origins[^1], row.Size), taskReach);
        else preview.HideReach();
    }

    private static bool IsWrongMode(BuildRow row, World world) => row.Definition.IsSandbox && !world.IsSandbox;

    // Skips the ones that don't fit. Returns the last building of the row, even if that is one of those.
    private Build AddWires(BuildRow row, World world)
    {
        bool isSingle = row.Origins.Count == 1;
        Build previous = row.FindFirstLink(world);
        Build last = null;
        for (int i = 0; i < row.Origins.Count; i++)
        {
            last = Build.NotInWorld(row.Definition, row.Origins[i], row.Rotation);
            if (!ghosts[i].IsValid) continue;
            if (previous != null) problem = AddWire(previous, last, isSingle);
            previous = row.IsWiredTogether ? last : null;
        }

        if (row.Target != null && previous != null) AddWire(previous, row.Target, false);
        return last;
    }

    private WireProblem AddWire(Build a, Build b, bool showsTooFar)
    {
        WireProblem found = WireRules.Check(WirePick.AllOf(a), WirePick.AllOf(b), pairs, new());
        if (found != WireProblem.None && !(showsTooFar && found == WireProblem.TooFar)) return found;
        bool goesBack = WireRules.IsBackwards(a, b, isBackwards);
        foreach ((WireEnd atA, WireEnd atB) in pairs)
        {
            wires.Add(WireLine.Between(atA, atB));
            arrows.Add(goesBack ? WireArrows.Between(atB, atA) : WireArrows.Between(atA, atB));
            voltage = atA.Voltage;
            Cost += Costs.OfWire(atA, atB);
        }
        return found;
    }

    public string Describe(BuildRow row)
    {
        int count = row.Origins.Count;
        if (count == 0) return "Let go to hang a wire between them, no poles needed";
        if (isWrongMode) return InspectTexts.WrongMode;
        if (tooExpensive == count) return "You don't have enough money for this yet";
        bool hasEnds = row.Source != null || row.Target != null;
        if (count > 1 || (row.Pull != Vector2Int.zero && hasEnds)) return DescribeRow(row);

        if (row.Source != null) return $"Hold and drag to run poles from the {row.Source.Definition.Title}";
        if (row.Definition.IsFixture) return FixtureTexts.GetHint(row.GetDefinition(row.Origins[0]), blocked > 0, slowsDown);
        if (row.Definition.IsJunction)
        {
            if (blocked > 0) return "It fits on free ground, or on a pipe that goes straight through it";
            return slowsDown
                ? "Click to place, but it slows down this line. Better use a higher tier"
                : "Click to place, also on top of a pipe. R to rotate";
        }
        if (blocked > 0) return "Something is in the way";
        if (row.IsChained && row.LastPlaced != null && row.CanChain)
            return problem == WireProblem.TooFar
                ? $"Too far for a wire to the last one, it can be {row.Definition.Power.Reach:0} m"
                : "Click to place it with a wire to the last one";
        if (!row.IsPole) return "R to rotate, hold and drag to build a row";
        return row.LastPlaced == null
            ? "Click to place, hold and drag for a line of poles"
            : "Hold and drag for a line, or Shift+click to wire it to the last one";
    }

    private string DescribeRow(BuildRow row)
    {
        int fitting = row.Origins.Count - blocked - tooExpensive;
        string text = row.IsPole ? ConstructionTool.Count(fitting, "pole") : $"{fitting} in a row";
        if (row.IsLongest) text += ", the most at once";
        if (blocked > 0) text += blocked == 1 ? ", 1 doesn't fit" : $", {blocked} don't fit";
        if (tooExpensive > 0) text += $", no money for {tooExpensive} more";
        if (row.CanChain && !row.IsWiredTogether) text += ", Shift to wire them together";
        return text + ", right click to cancel";
    }
}
