using System.Collections.Generic;
using UnityEngine;

// Every recipe in the game, looked up by what it makes, what it needs or the machine that runs it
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

    private readonly List<Entry> entries = new();
    private readonly List<ResourceDefinition> resources = new();

    // Sorted by group, and by menu order within a group
    public IReadOnlyList<ResourceDefinition> Resources => resources;

    public RecipeBook(IReadOnlyList<BuildDefinition> machines)
    {
        HashSet<ResourceDefinition> known = new();
        foreach (BuildDefinition machine in machines)
        {
            if (machine == null || machine.Recipes == null) continue;
            foreach (RecipeDefinition recipe in machine.Recipes)
            {
                if (recipe == null) continue;
                entries.Add(new Entry { Machine = machine, Recipe = recipe });
                foreach (ResourceAmount input in recipe.Inputs) known.Add(input.Resource);
                foreach (ResourceAmount output in recipe.Outputs) known.Add(output.Resource);
            }
        }

        known.Remove(null);
        resources.AddRange(known);
        resources.Sort((a, b) => a.Group != b.Group
            ? a.Group.CompareTo(b.Group)
            : a.MenuOrder.CompareTo(b.MenuOrder));
    }

    public List<Entry> GetRecipes(BuildDefinition machine) => entries.FindAll(e => e.Machine == machine);

    // Slowest machine first. Leaves out recipes that only borrow it, like a boiler that gives its water back.
    public List<Entry> GetMakers(ResourceDefinition resource)
    {
        List<Entry> makers = entries.FindAll(e => Makes(e.Recipe, resource));
        makers.Sort((a, b) => a.GetOutputRate(resource).CompareTo(b.GetOutputRate(resource)));
        return makers;
    }

    public List<Entry> GetUsers(ResourceDefinition resource) =>
        entries.FindAll(e => Contains(e.Recipe.Inputs, resource));

    // More comes out than goes in, or it comes out hotter
    private static bool Makes(RecipeDefinition recipe, ResourceDefinition resource)
    {
        int gained = 0;
        float before = float.MinValue, after = float.MinValue;
        foreach (ResourceAmount output in recipe.Outputs)
        {
            if (output.Resource != resource) continue;
            gained += output.Amount;
            after = output.TypicalTemperature;
        }
        if (gained == 0) return false;

        foreach (ResourceAmount input in recipe.Inputs)
        {
            if (input.Resource != resource) continue;
            gained -= input.Amount;
            before = Mathf.Max(before, input.TypicalTemperature);
        }
        return gained > 0 || after > before;
    }

    private static bool Contains(ResourceAmount[] amounts, ResourceDefinition resource)
    {
        foreach (ResourceAmount amount in amounts)
            if (amount.Resource == resource) return true;
        return false;
    }
}
