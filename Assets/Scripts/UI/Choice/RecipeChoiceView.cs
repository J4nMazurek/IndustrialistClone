using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The panel to choose what a machine with several recipes makes. At the top is Automatic: then it makes what arrives.
// The number keys pick one too. What was picked is in Build.ChosenRecipe.
public class RecipeChoiceView
{
    public event Action<RecipeDefinition> Picked;   // null = automatic

    private readonly Label title;
    private readonly ScrollView list;
    private readonly List<RecipeDefinition> shown = new();   // by its key. 0 is null, for automatic

    public RecipeChoiceView(VisualElement root)
    {
        title = root.Q<Label>("recipe-choice-title");
        list = root.Q<ScrollView>("recipe-choice-list");
    }

    public void Open(Build build)
    {
        BuildDefinition machine = build.Definition;
        title.text = machine.Title;
        list.Clear();
        list.scrollOffset = Vector2.zero;
        shown.Clear();
        Add(build, null, CreateBox("choose-automatic",
            Text(RecipeTexts.Automatic, "choose-title"),
            Text("Makes whatever fits what arrives first", "choose-about")));
        foreach (RecipeDefinition recipe in machine.Recipes) Add(build, recipe, CreateRecipe(machine, recipe));
    }

    private void Add(Build build, RecipeDefinition recipe, VisualElement content)
    {
        bool isChosen = build.ChosenRecipe == recipe;
        shown.Add(recipe);
        list.Add(CreateButton(isChosen ? "choose selected" : "choose", () => Picked?.Invoke(recipe),
            Text((shown.Count - 1).ToString(), "choose-key"), content, Text(isChosen ? "Chosen" : "", "choose-mark")));
    }

    // True if a number key picked one
    public bool TryUseKeys()
    {
        if (Keyboard.current == null) return false;
        for (int i = 0; i < shown.Count && i < 10; i++)
        {
            Key key = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1), pad = Key.Numpad0 + i;
            if (!Keyboard.current[key].wasPressedThisFrame && !Keyboard.current[pad].wasPressedThisFrame) continue;
            Picked?.Invoke(shown[i]);
            return true;
        }
        return false;
    }

    private static VisualElement CreateRecipe(BuildDefinition machine, RecipeDefinition recipe)
    {
        VisualElement line = CreateBox("choose-line", CreateAmounts(recipe.Inputs), Text("→", "choose-arrow"));
        if (recipe.Outputs.Length > 0) line.Add(CreateAmounts(recipe.Outputs));
        else line.Add(Text(RecipeCards.GetGain(machine), "choose-about"));
        return CreateBox("choose-recipe",
            CreateBox("choose-head", Text(RecipeTexts.GetName(machine, recipe), "choose-title"), Text(Describe(recipe), "choose-about")), line);
    }

    private static VisualElement CreateAmounts(ResourceAmount[] amounts)
    {
        VisualElement box = CreateBox("choose-amounts");
        foreach (ResourceAmount amount in amounts)
            box.Add(CreateBox("choose-amount", Picture(amount.Icon, "choose-icon"), Name($"{amount.Amount} {amount.Name}", "choose-name")));
        return box;
    }

    // "10 s, sells for $1,200 a minute"
    private static string Describe(RecipeDefinition recipe)
    {
        float worth = 0f;
        foreach (ResourceAmount output in recipe.Outputs) worth += output.Resource.Price * output.Amount;
        string time = Number(recipe.Duration) + " s";
        return worth > 0f ? $"{time}, sells for {Price(Mathf.Round(worth / recipe.Duration * 60f))} a minute" : time;
    }
}
