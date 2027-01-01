using System;

// The names of the recipes of a machine, for where the player chooses one. A recipe is named after what it makes:
// "Iron Ingot", or "Electric Motor from Magnet" when another one makes the same.
public static class RecipeTexts
{
    public const string Automatic = "Automatic";

    // What comes out and didn't go in as well, and of that what is worth the most. What a recipe without any is about, is
    // its first input.
    public static ResourceAmount GetMain(RecipeDefinition recipe)
    {
        ResourceAmount best = recipe.Outputs.Length > 0 ? recipe.Outputs[0] : recipe.Inputs[0];
        float most = float.NegativeInfinity;
        foreach (ResourceAmount output in recipe.Outputs)
        {
            float worth = output.Resource.Price * output.Amount;
            if (worth <= most || Has(recipe.Inputs, output.Resource)) continue;
            (best, most) = (output, worth);
        }
        return best;
    }

    public static string GetName(BuildDefinition machine, RecipeDefinition recipe)
    {
        ResourceAmount main = GetMain(recipe);
        RecipeDefinition same = Array.Find(machine.Recipes, other => other != recipe && GetMain(other).Resource == main.Resource);
        if (same == null) return main.Name;
        foreach (ResourceAmount input in recipe.Inputs)
            if (!Has(same.Inputs, input.Resource)) return $"{main.Name} from {input.Name}";
        return $"{main.Name} from {recipe.Inputs[0].Name}";
    }

    // By their number on the board
    public static string[] GetNames(BuildDefinition machine)
    {
        string[] names = new string[machine.Recipes.Length + 1];
        names[0] = Automatic;
        for (int i = 0; i < machine.Recipes.Length; i++) names[i + 1] = GetName(machine, machine.Recipes[i]);
        return names;
    }

    // 0 = automatic
    public static int GetNumber(BuildDefinition machine, RecipeDefinition recipe) => recipe == null ? 0 : Array.IndexOf(machine.Recipes, recipe) + 1;

    private static bool Has(ResourceAmount[] amounts, ResourceDefinition resource) => Array.Exists(amounts, amount => amount.Resource == resource);
}
