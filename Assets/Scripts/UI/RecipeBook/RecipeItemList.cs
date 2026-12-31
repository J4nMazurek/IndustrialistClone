using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// All items and fluids by group, or those the search finds. The buttons above the list show one group at a time.
// The recipe book has one, and so has the panel to pick something for a building.
public class RecipeItemList
{
    // From what comes out of the ground to what is sold. The enum can't have this order, because its numbers are saved.
    private static readonly ResourceGroup[] Order =
    {
        ResourceGroup.Raw, ResourceGroup.Crushed, ResourceGroup.Metal, ResourceGroup.Parts, ResourceGroup.Materials,
        ResourceGroup.Goods, ResourceGroup.Fluids, ResourceGroup.Nuclear, ResourceGroup.Waste
    };

    public event Action<ResourceDefinition, bool> Clicked;   // true = its hot version
    public event Action GroupPicked;

    public ResourceDefinition First { get; private set; }   // what enter opens, null if nothing was found
    public bool IsFirstHot { get; private set; }

    private readonly VisualElement root;
    private readonly VisualElement groupRow;
    private readonly IReadOnlyList<ResourceDefinition> resources;
    private readonly bool showsHot;   // Hot Water and Hot Coolant get a button of their own
    private readonly Dictionary<(ResourceDefinition Resource, bool IsHot), Button> buttons = new();
    private ResourceGroup? shownGroup;   // null = all of them

    public RecipeItemList(VisualElement root, VisualElement groupRow, IReadOnlyList<ResourceDefinition> resources, bool showsHot = false)
    {
        this.root = root;
        this.groupRow = groupRow;
        this.resources = resources;
        this.showsHot = showsHot;
    }

    // A search looks through all groups
    public void Refresh(string query)
    {
        bool isSearching = query.Length > 0;
        root.Clear();
        buttons.Clear();
        First = null;

        groupRow.Clear();
        AddGroupButton("All", null, isSearching);
        foreach (ResourceGroup group in Order)
        {
            List<ResourceDefinition> all = Find(group, "");
            if (all.Count == 0) continue;
            AddGroupButton(group.ToString(), group, isSearching);
            if (isSearching || shownGroup == null || shownGroup == group) AddGroup(group, isSearching ? Find(group, query) : all, query);
        }
        if (First == null) root.Add(Text($"No item is called \"{query}\".", "empty"));
    }

    // Shows which one is open. It can also be a machine, then none of them is.
    public void Mark(ScriptableObject open, bool isHot = false)
    {
        foreach (((ResourceDefinition resource, bool isHotOne), Button button) in buttons)
            button.EnableInClassList("selected", resource == open && isHotOne == isHot);
    }

    private List<ResourceDefinition> Find(ResourceGroup group, string query)
    {
        List<ResourceDefinition> found = new();
        foreach (ResourceDefinition resource in resources)
            if (resource.Group == group && (Matches(resource.DisplayName, query) || Matches(resource.HotName ?? "", query)))
                found.Add(resource);
        return found;
    }

    private void AddGroupButton(string title, ResourceGroup? group, bool isSearching)
    {
        Button button = CreateButton("chip", () =>
        {
            shownGroup = group;
            GroupPicked?.Invoke();
        }, Text(title));
        button.EnableInClassList("selected", !isSearching && shownGroup == group);
        groupRow.Add(button);
    }

    private void AddGroup(ResourceGroup group, List<ResourceDefinition> found, string query)
    {
        if (found.Count == 0) return;
        VisualElement items = CreateBox("items");
        foreach (ResourceDefinition resource in found)
        {
            bool hasHot = showsHot && resource.HasHotVersion;
            if (!hasHot || Matches(resource.DisplayName, query)) items.Add(CreateItem(resource, false));
            if (hasHot && Matches(resource.HotName, query)) items.Add(CreateItem(resource, true));
        }
        root.Add(Text(group.ToString(), "group-title"));
        root.Add(items);
        if (First != null) return;
        First = found[0];
        IsFirstHot = showsHot && First.HasHotVersion && !Matches(First.DisplayName, query);
    }

    private Button CreateItem(ResourceDefinition resource, bool isHot)
    {
        Button button = CreateButton("item", () => Clicked?.Invoke(resource, isHot),
            Picture(isHot && resource.HotIcon != null ? resource.HotIcon : resource.Icon, "item-icon"),
            Name(isHot ? resource.HotName : resource.DisplayName, "item-name"));
        buttons[(resource, isHot)] = button;
        return button;
    }
}
