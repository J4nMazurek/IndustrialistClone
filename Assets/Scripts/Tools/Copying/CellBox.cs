using System.Collections.Generic;
using UnityEngine;

// A rectangle of grid cells, for selecting things by dragging. Both corners are part of it.
public readonly struct CellBox
{
    public Vector2Int Min { get; }
    public Vector2Int Max { get; }
    public Vector2Int Size => Max - Min + Vector2Int.one;

    public CellBox(Vector2Int corner, Vector2Int otherCorner)
    {
        Min = Vector2Int.Min(corner, otherCorner);
        Max = Vector2Int.Max(corner, otherCorner);
    }

    public bool IsSameAs(CellBox other) => Min == other.Min && Max == other.Max;

    public bool Contains(Vector2Int cell) => Touches(cell, Vector2Int.one);

    // Whether any cell of something with this position and size is in the box
    public bool Touches(Vector2Int position, Vector2Int size) =>
        position.x <= Max.x && position.y <= Max.y &&
        position.x + size.x > Min.x && position.y + size.y > Min.y;

    // Everything that touches the box. Clears the lists first.
    public void Collect(World world, List<Build> builds, List<Pipe> pipes)
    {
        builds.Clear();
        pipes.Clear();
        foreach (Build build in world.Builds.Values)
            if (Touches(build.Position, build.Size)) builds.Add(build);
        foreach (Pipe pipe in world.Pipes.Values)
            if (Contains(pipe.Position)) pipes.Add(pipe);
    }
}
