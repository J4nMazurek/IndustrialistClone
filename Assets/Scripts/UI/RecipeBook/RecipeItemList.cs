using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The left side of the recipe book: all items and fluids in columns, or those the search finds.
public class RecipeItemList
{
    // The same as in GameHUD.uss, so change them together
    private const float ItemHeight = 33f;         // height of .item
    private const float GroupTitleHeight = 29f;   // height of .group-title
    private const int ColumnCount = 3;            // as many as fit, .item-column is 163 wide

    private const float SpareItems = 1.1f;        // room at the end of a column, because groups don't split evenly
    private const float FewestItems = 10f;        // a column is at least this many items high

    public event Action<ResourceDefinition> Clicked;

    public ResourceDefinition First { get; private set; }   // what enter opens, null if nothing was found

    private readonly VisualElement root;
    private readonly IReadOnlyList<ResourceDefinition> resources;
    private readonly Dictionary<ResourceDefinition, Button> buttons = new();

    public RecipeItemList(VisualElement root, IReadOnlyList<ResourceDefinition> resources)
    {
        this.root = root;
        this.resources = resources;
    }

    public void Refresh(string query)
    {
        root.Clear();
        buttons.Clear();

        List<ResourceDefinition> found = Find(query);
        First = found.Count > 0 ? found[0] : null;
        if (found.Count == 0) root.Add(Text($"No item is called \"{query}\".", "empty"));
        else FillColumns(found);
    }

    // Shows which one is open. It can also be a machine, then none of them is.
    public void Mark(ScriptableObject open)
    {
        foreach ((ResourceDefinition resource, Button button) in buttons)
            button.EnableInClassList("selected", resource == open);
    }

    private List<ResourceDefinition> Find(string query)
    {
        List<ResourceDefinition> found = new();
        foreach (ResourceDefinition resource in resources)
            if (Matches(resource.DisplayName, query) || Matches(resource.HotName ?? "", query)) found.Add(resource);
        return found;
    }

    // Fills the columns evenly, and keeps a title together with its first item
    private void FillColumns(List<ResourceDefinition> found)
    {
        float columnHeight = GetColumnHeight(found);
        VisualElement column = null;
        float used = 0f;
        for (int i = 0; i < found.Count; i++)
        {
            float height = GetHeight(found, i);
            bool isFull = used + height > columnHeight && root.childCount < ColumnCount;
            if (column == null || isFull)
            {
                column = CreateBox("item-column");
                root.Add(column);
                used = 0f;
            }
            used += height;

            if (StartsGroup(found, i)) column.Add(Text(found[i].Group.ToString(), "group-title"));
            column.Add(AddButton(found[i]));
        }
    }

    private static float GetColumnHeight(List<ResourceDefinition> found)
    {
        float total = 0f;
        for (int i = 0; i < found.Count; i++) total += GetHeight(found, i);
        return Mathf.Max(total / ColumnCount + SpareItems * ItemHeight, FewestItems * ItemHeight);
    }

    // With the title of its group above it, if it is the first one
    private static float GetHeight(List<ResourceDefinition> found, int index) =>
        StartsGroup(found, index) ? ItemHeight + GroupTitleHeight : ItemHeight;

    private static bool StartsGroup(List<ResourceDefinition> found, int index) =>
        index == 0 || found[index - 1].Group != found[index].Group;

    private Button AddButton(ResourceDefinition resource)
    {
        Button button = CreateButton("item", () => Clicked?.Invoke(resource),
            Picture(resource.Icon, "item-icon"),
            Name(resource.DisplayName, "item-name"));
        buttons[resource] = button;
        return button;
    }
}
