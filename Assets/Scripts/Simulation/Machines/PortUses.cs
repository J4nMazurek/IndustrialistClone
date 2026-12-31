using System.Collections.Generic;
using UnityEngine;

// Something that goes through a port of a building
public struct PortUse
{
    public ResourceDefinition Resource;
    public float Temperature;
    public float PerSecond;   // at full speed, 0 = it depends

    public readonly string Name => Resource.GetName(Temperature);
    public readonly Sprite Icon => Resource.GetIcon(Temperature);
}

// Finds out what belongs at a port: for the recipe that runs, or for all of them while the machine hasn't picked one.
public static class PortUses
{
    public static void Find(Build build, int node, List<PortUse> uses)
    {
        uses.Clear();
        if (build.Definition.HasInnerPipes) return;

        ResourceDefinition held = build.Task?.GetPortResource(node);
        if (held != null)
        {
            uses.Add(new PortUse { Resource = held, Temperature = build.Task.GetPortTemperature(held) });
            return;
        }

        // The recipes of a task that does the work itself only say what fits, all of them together
        if (build.ActiveRecipe != null && build.Task is not { RunsRecipe: false }) Add(build, node, build.ActiveRecipe, uses);
        else foreach (RecipeDefinition recipe in build.Definition.Recipes) Add(build, node, recipe, uses);
    }

    private static void Add(Build build, int node, RecipeDefinition recipe, List<PortUse> uses)
    {
        bool isInput = build.Definition.Nodes[node].Direction == NodeDirection.Input;
        ResourceAmount[] amounts = isInput ? recipe.Inputs : recipe.Outputs;
        int slot = build.GetSlot(node);
        if (slot < 0 || slot >= amounts.Length) return;

        ResourceAmount amount = amounts[slot];
        PortUse use = new()
        {
            Resource = amount.Resource, Temperature = amount.TypicalTemperature,
            PerSecond = build.Task is { RunsRecipe: false } ? 0f : amount.Amount / recipe.Duration
        };
        int same = uses.FindIndex(other => other.Name == use.Name);
        if (same < 0) uses.Add(use);
        else if (!Mathf.Approximately(uses[same].PerSecond, use.PerSecond)) uses[same] = new PortUse
        {
            Resource = use.Resource, Temperature = use.Temperature
        };
    }
}
