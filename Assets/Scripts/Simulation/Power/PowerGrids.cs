using System.Collections.Generic;

// Groups all buildings that are joined by wires into power grids, and does that again after something changed.
// Belongs to a World.
public class PowerGrids
{
    private readonly World world;
    private readonly List<PowerGrid> grids = new();
    private bool isOutdated;

    public PowerGrids(World world) => this.world = world;

    // Call it after a change to wires. The next step rebuilds everything at once.
    public void MarkOutdated() => isOutdated = true;

    public void Tick(float deltaTime)
    {
        if (isOutdated) Rebuild();
        foreach (PowerGrid grid in grids) grid.Tick(deltaTime);
    }

    // Nothing is lost here, because what a building holds is stored in the building itself
    private void Rebuild()
    {
        isOutdated = false;
        grids.Clear();
        HashSet<Build> grouped = new();

        foreach (Build build in world.Builds.Values)
        {
            if (build.Wires.Count == 0) Disconnect(build);
            else if (grouped.Add(build)) grids.Add(new PowerGrid(FindJoined(build, grouped)));
        }
    }

    // Forgets what the last grid told a building that has no wires now
    private static void Disconnect(Build build)
    {
        build.LosePower();
        build.HasSource = false;
        build.IsFull = false;
        build.PowerFlow = 0f;
        build.PowerPassed = 0f;
        build.BlockedBy = null;
    }

    // Everything that can be reached over wires, the first building included
    private static List<Build> FindJoined(Build first, HashSet<Build> grouped)
    {
        List<Build> joined = new() { first };
        for (int i = 0; i < joined.Count; i++)   // the list grows while it goes through
            foreach (Wire wire in joined[i].Wires)
            {
                Build other = wire.GetOther(joined[i]);
                if (grouped.Add(other)) joined.Add(other);
            }
        return joined;
    }
}
