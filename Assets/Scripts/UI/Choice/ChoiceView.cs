using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// The panel to pick an item or fluid for a building, like what a sorter sends straight on. Works for every building
// that Has Choice on its definition. What was picked is in Build.Choice.
public class ChoiceView
{
    public event Action<ResourceDefinition> Picked;   // null = nothing

    public HUDSearch Search { get; }

    private readonly IReadOnlyList<ResourceDefinition> resources;
    private readonly VisualElement list, groups;
    private readonly ScrollView scroll;
    private readonly Label title, hint;
    private readonly Button nothing;

    private RecipeItemList items;
    private ResourceDefinition picked;   // before anything is clicked

    public ChoiceView(VisualElement root, IReadOnlyList<ResourceDefinition> resources)
    {
        this.resources = resources;
        list = root.Q("choice-list");
        groups = root.Q("choice-groups");
        scroll = root.Q<ScrollView>("choice-scroll");
        title = root.Q<Label>("choice-title");
        hint = root.Q<Label>("choice-hint");
        nothing = root.Q<Button>("choice-nothing");
        nothing.clicked += () => Picked?.Invoke(null);

        Search = new HUDSearch(root.Q<TextField>("choice-search"));
        Search.Changed += Refresh;
        Search.Submitted += PickFirstFound;
    }

    public void Open(Build build)
    {
        List<ResourceDefinition> fitting = new();
        foreach (ResourceDefinition resource in resources)
            if (build.Definition.Handles(resource.Kind)) fitting.Add(resource);
        items = new RecipeItemList(list, groups, fitting);
        items.Clicked += resource => Picked?.Invoke(resource);
        items.GroupPicked += ShowGroup;

        picked = build.Choice;
        title.text = build.Definition.Title;
        hint.text = HUDParts.Tighten(build.Definition.ChoiceHint);
        nothing.EnableInClassList("selected", picked == null);
        Refresh();
    }

    private void ShowGroup()
    {
        if (Search.HasQuery) Search.Clear();   // refreshes too
        else Refresh();
    }

    private void Refresh()
    {
        if (items == null) return;   // not opened yet
        scroll.scrollOffset = Vector2.zero;
        items.Refresh(Search.Query);
        items.Mark(picked);
    }

    private void PickFirstFound()
    {
        if (Search.HasQuery && items.First != null) Picked?.Invoke(items.First);
    }
}
