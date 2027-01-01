using System.Collections.Generic;
using UnityEngine;

// Warns before a line joins waste to a depot, which costs money, or to something that throws it away, which is dirty.
public static class WasteHints
{
    private const float DirtyFrom = 10f;   // ResourceDefinition.Pollution

    // What is at one end of the line
    private class End
    {
        public readonly List<ResourceDefinition> Brings = new();
        public Build Depot, Dump;
    }

    private static readonly List<PortUse> uses = new();

    // Null if there is nothing to warn for
    public static string Find(World world, Vector2Int start, Vector2Int end, ResourceKind kind)
    {
        End first = Look(world, start, kind);
        if (start == end) return Describe(world, first, first);
        End last = Look(world, end, kind);
        return Describe(world, first, last) ?? Describe(world, last, first);
    }

    private static string Describe(World world, End from, End to)
    {
        foreach (ResourceDefinition resource in from.Brings)
        {
            if (to.Dump != null && (resource.IsWaste || resource.Pollution >= DirtyFrom))
                return $"{resource.DisplayName} in the {to.Dump.Definition.Title} makes the air very dirty";
            if (to.Depot != null && resource.IsWaste && !world.IsSandbox)
                return $"{resource.DisplayName} is waste. You pay the {to.Depot.Definition.Title} {HUDTexts.WastePrice(resource)}";
        }
        return null;
    }

    private static End Look(World world, Vector2Int cell, ResourceKind kind)
    {
        End end = new();
        if (world.TryGetPipe(cell, out Pipe pipe) && pipe.Network != null)
        {
            foreach (NodeState content in pipe.Network.Contents)
                if (content.Amount > 0) end.Brings.Add(content.Resource);
            foreach ((Build build, int node) in pipe.Network.Ports) AddPort(end, build, node);
        }

        foreach (PipeSides side in PipeSidesExtensions.Each)
        {
            Vector2Int behind = cell + side.Offset();
            if (!world.TryGetBuild(behind, out Build build)) continue;
            for (int i = 0; i < build.Nodes.Length; i++)
                if (build.GetPipeCell(i) == cell && build.GetNodeCell(i) == behind && build.Definition.Nodes[i].Kind == kind)
                    AddPort(end, build, i);
        }
        return end;
    }

    private static void AddPort(End end, Build build, int node)
    {
        if (build.ThrowsAway) end.Dump = build;
        else if (build.Task is DepotTask) end.Depot = build;
        else if (build.Definition.Nodes[node].Direction == NodeDirection.Output)
        {
            PortUses.Find(build, node, uses);
            foreach (PortUse use in uses) end.Brings.Add(use.Resource);
        }
    }
}
