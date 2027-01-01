using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The recipe book: every item on the left, and a page with how to make and use the chosen one.
// The trail above the page leads back to the pages before it. Pins are the recipes that stay on screen.
public class RecipeBookView
{
    public event Action<BuildDefinition> BuildWanted;
    public event Action OpenWanted;   // a pinned recipe was clicked

    public HUDSearch Search { get; }
    public PinnedRecipes Pins { get; }

    private readonly RecipeBook book;
    private readonly RecipeItemList items;
    private readonly RecipeCards cards = new();
    private readonly ScrollView itemScroll;
    private readonly ScrollView page;
    private readonly VisualElement trailRow;
    private readonly VisualElement pageBody;

    private readonly List<ScriptableObject> trail = new();   // resources and buildings, the last one is open

    public RecipeBookView(VisualElement root, PinnedRecipes pins, RecipeBook book)
    {
        this.book = book;
        page = root.Q<ScrollView>("recipe-page");
        trailRow = root.Q("trail");
        pageBody = root.Q("page-body");
        itemScroll = root.Q<ScrollView>("item-scroll");
        items = new RecipeItemList(root.Q("item-list"), root.Q("item-groups"), book.Resources);
        items.Clicked += (resource, _) => OpenFresh(resource);
        items.GroupPicked += ShowGroup;

        cards.ThingClicked += Follow;
        cards.BuildWanted += machine => BuildWanted?.Invoke(machine);
        cards.PinClicked += pins.Toggle;

        Pins = pins;
        Pins.Changed += RefreshPage;
        Pins.Clicked += OpenPinned;

        Search = new HUDSearch(root.Q<TextField>("recipe-search"));
        Search.Changed += RefreshItems;
        Search.Submitted += OpenFirstFound;
        Search.ErasedEmpty += GoOnePageBack;

        if (book.Resources.Count > 0) trail.Add(book.Resources[0]);
        RefreshItems();
        RefreshPage();
    }

    // Starts a new trail
    public void OpenFresh(ScriptableObject subject)
    {
        trail.Clear();
        trail.Add(subject);
        TurnPage();
    }

    // Adds to the trail, or goes back if it is already on it
    private void Follow(ScriptableObject subject)
    {
        int visited = trail.IndexOf(subject);
        if (visited >= 0)
        {
            GoBackTo(visited);
            return;
        }
        trail.Add(subject);
        TurnPage();
    }

    private void GoBackTo(int index)
    {
        trail.RemoveRange(index + 1, trail.Count - index - 1);
        TurnPage();
    }

    private void GoOnePageBack()
    {
        if (trail.Count > 1) GoBackTo(trail.Count - 2);
    }

    private void OpenFirstFound()
    {
        if (!Search.HasQuery || items.First == null) return;
        ResourceDefinition found = items.First;   // clearing the search changes it
        Search.Clear();
        OpenFresh(found);
    }

    private void OpenPinned(BuildDefinition machine)
    {
        OpenFresh(machine);
        OpenWanted?.Invoke();
    }

    private void TurnPage()
    {
        RefreshPage();
        items.Mark(trail[^1]);
        page.scrollOffset = Vector2.zero;
        PlayFrom(pageBody, "turning");
    }

    private void ShowGroup()
    {
        if (Search.HasQuery) Search.Clear();   // refreshes too
        else RefreshItems();
    }

    private void RefreshItems()
    {
        itemScroll.scrollOffset = Vector2.zero;
        items.Refresh(Search.Query);
        if (trail.Count > 0) items.Mark(trail[^1]);
    }

    private void RefreshPage()
    {
        trailRow.Clear();
        pageBody.Clear();
        if (trail.Count == 0) return;

        for (int i = 0; i < trail.Count - 1; i++)
        {
            int index = i;
            trailRow.Add(CreateButton("trail-step", () => GoBackTo(index), Text(GetTitle(trail[i]))));
            trailRow.Add(Text("›", "trail-arrow"));
        }

        if (trail[^1] is BuildDefinition machine)
        {
            List<RecipeBook.Entry> recipes = book.GetRecipes(machine);
            AddPageTitle(machine.Icon, machine.Title);
            AddRecipes(recipes.Count == 1 ? "Its recipe" : "Its recipes", recipes, null, "This building has no recipe.");
        }
        else if (trail[^1] is ResourceDefinition resource)
        {
            AddPageTitle(resource.Icon, resource.DisplayName);
            pageBody.Add(resource.CanBeSold ? Text($"A depot pays {Price(resource.Price)} for one", "page-price")
                : resource.IsWaste ? Text($"Waste: you pay a depot {Price(-resource.Price)} to take one", "page-price costs")
                : Text("Nobody buys this", "page-no-price"));
            if (resource.Pollution > 0f) pageBody.Add(Text(GetDirt(resource), "page-no-price"));
            AddRecipes("How to make it", book.GetMakers(resource), resource, "No machine makes this yet.");
            AddRecipes("What it's used for", book.GetUsers(resource), resource, "No machine uses this yet.");
        }
    }

    // For things that are worth a lot each, like a fuel rod, it tells it for one
    private static string GetDirt(ResourceDefinition resource)
    {
        bool isForOne = resource.Pollution >= 1000f;
        float percent = isForOne ? resource.Pollution / 1000f : resource.Pollution;
        return $"{(resource.Kind == ResourceKind.Item ? "Burning" : "Draining")} {(isForOne ? "one" : Count(1000))} adds {Number(percent)}% pollution";
    }

    private static string GetTitle(ScriptableObject subject) =>
        subject is BuildDefinition machine ? machine.Title : ((ResourceDefinition)subject).DisplayName;

    private void AddPageTitle(Sprite icon, string title) =>
        pageBody.Add(CreateBox("page-title", Picture(icon, "page-icon"), Text(title, "page-name")));

    // subject is the resource the page is about, null on the page of a machine
    private void AddRecipes(string title, List<RecipeBook.Entry> recipes, ResourceDefinition subject, string ifNone)
    {
        pageBody.Add(Text(title, "page-heading"));
        foreach (RecipeBook.Entry entry in recipes) pageBody.Add(cards.Create(entry, subject, Pins.Contains(entry)));
        if (recipes.Count == 0) pageBody.Add(Text(ifNone, "empty"));
    }
}
