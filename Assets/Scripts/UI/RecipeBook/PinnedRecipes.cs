using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The recipes the player pinned. They stay on screen in both views.
public class PinnedRecipes
{
    public event Action Changed;
    public event Action<BuildDefinition> Clicked;

    private readonly VisualElement root;
    private readonly int mostPins;
    private readonly List<RecipeBook.Entry> pins = new();   // oldest first

    public PinnedRecipes(VisualElement root, int mostPins)
    {
        this.root = root;
        this.mostPins = mostPins;
    }

    public bool Contains(RecipeBook.Entry entry) => pins.Contains(entry);

    public IReadOnlyList<RecipeBook.Entry> All => pins;

    // The ones of a saved factory, instead of those that are there
    public void Set(IEnumerable<RecipeBook.Entry> entries)
    {
        pins.Clear();
        foreach (RecipeBook.Entry entry in entries)
            if (pins.Count < mostPins) pins.Add(entry);
        Refresh();
        Changed?.Invoke();
    }

    public bool IsUnder(Vector2 position) => IsOverChild(root, position);

    // Pins it or takes it off. When there is no room, the oldest one makes room.
    public void Toggle(RecipeBook.Entry entry)
    {
        bool wasPinned = pins.Remove(entry);
        if (!wasPinned)
        {
            if (pins.Count == mostPins) pins.RemoveAt(0);
            pins.Add(entry);
        }

        Refresh();
        if (!wasPinned) PlayFrom(root[root.childCount - 1], "dropping");
        Changed?.Invoke();
    }

    private void Refresh()
    {
        root.Clear();
        foreach (RecipeBook.Entry entry in pins) root.Add(CreatePin(entry));
    }

    private VisualElement CreatePin(RecipeBook.Entry entry)
    {
        RecipeDefinition recipe = entry.Recipe;
        Button card = CreateButton("pinned", () => Clicked?.Invoke(entry.Machine),
            CreateBox("pinned-top",
                Text(entry.Machine.Title, "pinned-name"),
                Text(Number(recipe.Duration) + " s", "pinned-time")));

        foreach (ResourceAmount input in recipe.Inputs) card.Add(CreateLine(input, recipe));
        if (recipe.Outputs.Length > 0) card.Add(CreateBox("pinned-rule"));
        foreach (ResourceAmount output in recipe.Outputs) card.Add(CreateLine(output, recipe));

        return CreateBox("pinned-holder", card, CreateButton("unpin", () => Toggle(entry), Text("×")));
    }

    private static VisualElement CreateLine(ResourceAmount amount, RecipeDefinition recipe) =>
        CreateBox("pinned-line",
            Picture(amount.Icon, "pinned-icon"),
            Text(amount.Amount + " " + amount.Name, "pinned-item"),
            Text(Rate(amount.Amount / recipe.Duration), "pinned-rate"));
}
