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
            // Undoing the paste takes the whole building away, so its settings aren't a step
            if (worldController.TryPlace(build.Definition, build.Rotation, origin + build.Position, out placed[i]))
                build.Settings.Apply(worldController.World, placed[i]);
        }
        if (plan.Cells.Count > 0) worldController.PlacePipes(plan.Cells);
        foreach (BuildCopy.CopiedWire wire in copy.Wires)
            worldController.TryConnect(new WireEnd(placed[wire.From], wire.FromPoint),
                new WireEnd(placed[wire.To], wire.ToPoint), out _);
        return placed;
    }

    // Keeps the charge and the wires to the rest of the factory. What was in the machines and pipes is lost,
    // the same as when they are deleted. Returns how many wires couldn't reach the new place.
    public static int Move(WorldController worldController, BuildCopy copy, PastePlan plan, Vector2Int origin,
        WorldSelection originals)
    {
        List<OutsideWire> outsideWires = FindOutsideWires(originals);
        foreach (int instanceID in originals.IDs) worldController.Remove(instanceID);
        plan.Fill(worldController.World, copy, origin, null);   // the pipes around it have changed
        Build[] placed = Paste(worldController, copy, plan, origin);

        for (int i = 0; i < placed.Length; i++) placed[i].TakeCharge(originals.Builds[i]);
        int lostWires = 0;
        foreach (OutsideWire wire in outsideWires)
        {
            WireEnd moved = new(placed[wire.Index], wire.Point);
            bool isBack = wire.GoesOut
                ? worldController.TryConnect(moved, wire.Other, out _)
                : worldController.TryConnect(wire.Other, moved, out _);
            if (!isBack) lostWires++;
        }
        return lostWires;
    }

    // A wire between something that moves and something that stays where it is
    private readonly struct OutsideWire
    {
        public readonly int Index;     // of the original that moves
        public readonly int Point;     // where it hangs on that, see WireEnd
        public readonly WireEnd Other;
        public readonly bool GoesOut;  // power goes from the one that moves to the other

        public OutsideWire(int index, int point, WireEnd other, bool goesOut)
        {
            Index = index;
            Point = point;
            Other = other;
            GoesOut = goesOut;
        }
    }

    private static List<OutsideWire> FindOutsideWires(WorldSelection originals)
    {
        List<OutsideWire> outsideWires = new();
        for (int i = 0; i < originals.Builds.Count; i++)
            foreach (Wire wire in originals.Builds[i].Wires)
            {
                bool goesOut = wire.From == originals.Builds[i];
                WireEnd moving = goesOut ? wire.Start : wire.End, staying = goesOut ? wire.End : wire.Start;
                if (!originals.IDs.Contains(staying.Build.InstanceID))
                    outsideWires.Add(new OutsideWire(i, moving.Point, staying, goesOut));
            }
        return outsideWires;
    }
}
