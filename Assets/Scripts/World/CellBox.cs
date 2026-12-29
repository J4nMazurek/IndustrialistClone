using System.Collections.Generic;
using UnityEngine;

// A rectangle of grid cells, for selecting things by dragging. Both corners are part of it.
public readonly struct CellBox
{
    public Vector2Int Min { get; }
    public Vector2Int Max { get; }
    public Vector2Int Size => Max - Min + Vector2Int.one;

    public CellBox(Vector2Int a, Vector2Int b)
    {
        Min = Vector2Int.Min(a, b);
        Max = Vector2Int.Max(a, b);
    }

    // Also counts when it only touches the box
    public bool Touches(Vector2Int position, Vector2Int size) =>
        position.x <= Max.x && position.y <= Max.y &&
        position.x + size.x > Min.x && position.y + size.y > Min.y;

    // Everything that touches the box. Clears the lists first.
    public void Collect(World world, List<Build> builds, List<Pipe> pipes)
    {
        builds.Clear();
        pipes.Clear();
        foreach (Build build in world.BuildInstances.Values)
            if (Touches(build.Position, build.Size)) builds.Add(build);
        foreach (Pipe pipe in world.Pipes.Values)
            if (Touches(pipe.Position, Vector2Int.one)) pipes.Add(pipe);
    }
}
