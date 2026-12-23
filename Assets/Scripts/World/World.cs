using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class World
{
    public SparseInfiniteGrid<int> Buildings { get; } = new(0);
    public Dictionary<int, Build> BuildInstances { get; } = new();

    private int nextInstanceID = 1;   // 0 means empty

    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Vector2Int size = definition.GetSize(rotation);

        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
                if (Buildings[position.x + x, position.y + y] != 0)
                    return false;

        return true;
    }

    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        build = null;

        if (!CanPlace(definition, rotation, position))
            return false;

        build = new Build(nextInstanceID++, definition, position, rotation);
        BuildInstances.Add(build.InstanceID, build);
        SetCells(build, build.InstanceID);
        return true;
    }

    public bool Remove(int instanceID)
    {
        if (!BuildInstances.Remove(instanceID, out Build build))
            return false;

        SetCells(build, 0);
        return true;
    }

    private void SetCells(Build build, int value)
    {
        for (int x = 0; x < build.Size.x; x++)
            for (int y = 0; y < build.Size.y; y++)
                Buildings[build.Position.x + x, build.Position.y + y] = value;
    }
}