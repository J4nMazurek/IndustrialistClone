using System;
using System.Collections.Generic;
using UnityEngine;

// Every recipe in the game, looked up by what it makes, what it needs or the machine that runs it.
public class RecipeBook
{
    public class Entry
    {
        public BuildDefinition Machine;
        public RecipeDefinition Recipe;

        // Per second, 0 if the recipe doesn't make it
        public float GetOutputRate(ResourceDefinition resource)
        {
            foreach (ResourceAmount output in Recipe.Outputs)
                if (output.Resource == resource) return output.Amount / Recipe.Duration;
            return 0f;
        }
    }

    // Everything that is in a recipe. Sorted by group, and by menu order within a group.
    public IReadOnlyList<ResourceDefinition> Resources => resources;

    private readonly List<Entry> entries = new();
    private readonly List<ResourceDefinition> resources = new();

    public RecipeBook(IReadOnlyList<BuildDefinition> machines)
    {
        foreach (BuildDefinition machine in machines)
            if (machine != null && machine.Recipes != null) AddRecipes(machine);
        CollectResources();
    }

    private void AddRecipes(BuildDefinition machine)
    {
        foreach (RecipeDefinition recipe in machine.Recipes)
            if (recipe != null) entries.Add(new Entry { Machine = machine, Recipe = recipe });
    }

    private void CollectResources()
    {
        HashSet<ResourceDefinition> known = new();
        foreach (Entry entry in entries)
        {
            foreach (ResourceAmount input in entry.Recipe.Inputs) known.Add(input.Resource);
            foreach (ResourceAmount output in entry.Recipe.Outputs) known.Add(output.Resource);
        }
        known.Remove(null);

        resources.AddRange(known);
        resources.Sort(CompareOrder);
    }

    private static int CompareOrder(ResourceDefinition a, ResourceDefinition b) =>
        a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.MenuOrder.CompareTo(b.MenuOrder);

    public Entry Find(Predicate<Entry> isRight) => entries.Find(isRight);

    public List<Entry> GetRecipes(BuildDefinition machine) => entries.FindAll(entry => entry.Machine == machine);

    // Slowest machine first. Leaves out recipes that only borrow it, like a boiler that gives its water back.
    public List<Entry> GetMakers(ResourceDefinition resource)
    {
        List<Entry> makers = entries.FindAll(entry => Makes(entry.Recipe, resource));
        makers.Sort((a, b) => a.GetOutputRate(resource).CompareTo(b.GetOutputRate(resource)));
        return makers;
    }

    public List<Entry> GetUsers(ResourceDefinition resource) =>
        entries.FindAll(entry => Contains(entry.Recipe.Inputs, resource));

    // More comes out than goes in, or it comes out hotter
    private static bool Makes(RecipeDefinition recipe, ResourceDefinition resource)
    {
        int gained = 0;
        float temperatureAfter = float.MinValue;
        foreach (ResourceAmount output in recipe.Outputs)
        {
            if (output.Resource != resource) continue;
            gained += output.Amount;
            temperatureAfter = output.TypicalTemperature;
        }
        if (gained == 0) return false;

        float temperatureBefore = float.MinValue;
        foreach (ResourceAmount input in recipe.Inputs)
        {
            if (input.Resource != resource) continue;
            gained -= input.Amount;
            temperatureBefore = Mathf.Max(temperatureBefore, input.TypicalTemperature);
        }
        return gained > 0 || temperatureAfter > temperatureBefore;
    }

    private static bool Contains(ResourceAmount[] amounts, ResourceDefinition resource)
    {
        foreach (ResourceAmount amount in amounts)
            if (amount.Resource == resource) return true;
        return false;
    }
}
