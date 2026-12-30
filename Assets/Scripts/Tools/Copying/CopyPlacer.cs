using System.Collections.Generic;
using UnityEngine;

// Puts a copy in the world, as a new piece of the factory or in place of the originals.
public static class CopyPlacer
{
    // Only if the plan fits. Returns the new buildings, in the order of the copy.
    public static Build[] Paste(WorldController worldController, BuildCopy copy, PastePlan plan, Vector2Int origin)
    {
        Build[] placed = new Build[copy.Builds.Count];
        for (int i = 0; i < placed.Length; i++)
        {
            BuildCopy.CopiedBuild build = copy.Builds[i];
            worldController.TryPlace(build.Definition, build.Rotation, origin + build.Position, out placed[i]);
        }
        if (plan.Cells.Count > 0) worldController.PlacePipes(plan.Cells);
        foreach (BuildCopy.CopiedWire wire in copy.Wires) worldController.TryConnect(placed[wire.A], placed[wire.B]);
        return placed;
    }

    // Keeps the charge and the wires to the rest of the factory. What was in the machines and pipes is lost,
    // the same as when they are deleted. Returns how many wires couldn't reach the new place.
    public static int Move(WorldController worldController, BuildCopy copy, PastePlan plan, Vector2Int origin,
        WorldSelection originals)
    {
        List<(int index, Build other)> outsideWires = FindOutsideWires(originals);
        foreach (int instanceID in originals.IDs) worldController.Remove(instanceID);
        plan.Fill(worldController.World, copy, origin, null);   // the pipes around it have changed
        Build[] placed = Paste(worldController, copy, plan, origin);

        for (int i = 0; i < placed.Length; i++) placed[i].Stored = originals.Builds[i].Stored;
        int lostWires = 0;
        foreach ((int index, Build other) in outsideWires)
            if (!worldController.TryConnect(placed[index], other)) lostWires++;
        return lostWires;
    }

    // The index of the original each one hangs on, and the building at its other end that stays where it is
    private static List<(int index, Build other)> FindOutsideWires(WorldSelection originals)
    {
        List<(int index, Build other)> outsideWires = new();
        for (int i = 0; i < originals.Builds.Count; i++)
            foreach (Wire wire in originals.Builds[i].Wires)
            {
                Build other = wire.GetOther(originals.Builds[i]);
                if (!originals.IDs.Contains(other.InstanceID)) outsideWires.Add((i, other));
            }
        return outsideWires;
    }
}
