using System;
using UnityEngine;

// The sides of a grid cell, clockwise from above. North is +Z, east is +X. One value can be several sides.
[Flags]
public enum PipeSides : byte { None = 0, North = 1, East = 2, South = 4, West = 8, All = 15 }

public static class PipeSidesExtensions
{
    public static readonly PipeSides[] Each =
        { PipeSides.North, PipeSides.East, PipeSides.South, PipeSides.West };

    // Quarter turns clockwise, 0 to 3, the same direction buildings rotate in
    public static PipeSides Rotate(this PipeSides sides, int turns) =>
        (PipeSides)((((int)sides << turns) | ((int)sides >> (4 - turns))) & 15);

    public static PipeSides Opposite(this PipeSides sides) => sides.Rotate(2);

    // Swaps east and west
    public static PipeSides Mirror(this PipeSides sides)
    {
        PipeSides mirrored = sides & (PipeSides.North | PipeSides.South);
        if (sides.Has(PipeSides.East)) mirrored |= PipeSides.West;
        if (sides.Has(PipeSides.West)) mirrored |= PipeSides.East;
        return mirrored;
    }

    public static bool Has(this PipeSides sides, PipeSides side) => (sides & side) != 0;

    public static int Count(this PipeSides sides)
    {
        int count = 0;
        foreach (PipeSides side in Each)
            if (sides.Has(side)) count++;
        return count;
    }

    // Only for a single side
    public static Vector2Int Offset(this PipeSides side) => side switch
    {
        PipeSides.North => Vector2Int.up,
        PipeSides.East => Vector2Int.right,
        PipeSides.South => Vector2Int.down,
        PipeSides.West => Vector2Int.left,
        _ => Vector2Int.zero
    };

    // None if the cells aren't direct neighbours
    public static PipeSides Towards(this Vector2Int from, Vector2Int to)
    {
        foreach (PipeSides side in Each)
            if (from + side.Offset() == to) return side;
        return PipeSides.None;
    }
}
