using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The list of buildings, by category and tier or as search results
public class BuildMenuView
{
    private static readonly string[] CategoryNames = { "Power", "Factory", "Extractor", "Logistics" };
    private static readonly string[] SectionNames = { "Tier 1", "Tier 2", "Storage", "Power lines", "Depots" };

    private readonly VisualElement root;
    private readonly ScrollView list;
    private readonly Label detailName, detailSize, detailHint;
    private readonly Button[] tabs = new Button[CategoryNames.Length];
    private readonly List<BuildDefinition> buildings = new();
    private readonly RecipeBook book;

    private BuildCategory category = BuildCategory.Factory;
    private BuildDefinition first;     // what enter picks
    private VisualElement marked;      // the last one pointed at

    public HUDSearch Search { get; }

    public event Action<BuildDefinition> Chosen;
    public event Action<BuildDefinition> RecipesWanted;

    public BuildMenuView(VisualElement root, IReadOnlyList<BuildDefinition> definitions, RecipeBook book)
    {
        this.root = root;
        this.book = book;
        list = root.Q<ScrollView>("build-list");
        detailName = root.Q<Label>("detail-name");
        detailSize = root.Q<Label>("detail-size");
        detailHint = root.Q<Label>("detail-hint");

        for (int i = 0; i < tabs.Length; i++)
        {
            BuildCategory next = (BuildCategory)i;
            tabs[i] = root.Q<Button>(CategoryNames[i].ToLowerInvariant() + "-tab");
            tabs[i].clicked += () => ShowCategory(next);
        }

        foreach (BuildDefinition definition in definitions)
            if (definition != null) buildings.Add(definition);
        buildings.Sort((a, b) =>
            a.Category != b.Category ? a.Category.CompareTo(b.Category) :
            a.Section != b.Section ? a.Section.CompareTo(b.Section) :
            a.MenuOrder != b.MenuOrder ? a.MenuOrder.CompareTo(b.MenuOrder) :
            string.CompareOrdinal(a.Title, b.Title));

        Search = new HUDSearch(root.Q<TextField>("build-search"));
        Search.Changed += Refresh;
        Search.Submitted += () =>
        {
            if (Search.Query.Length > 0 && first != null) Chosen?.Invoke(first);
        };
        Refresh();
    }

    public void ShowCategory(BuildCategory next)
    {
        category = next;
        if (Search.Query.Length > 0) Search.Set("");   // refreshes too
        else Refresh();
    }

    private void Refresh()
    {
        bool searching = Search.Query.Length > 0;
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].EnableInClassList("selected", !searching && i == (int)category);

        list.Clear();
        list.scrollOffset = Vector2.zero;
        first = null;
        marked = null;

        VisualElement tiles = null;
        BuildDefinition previous = null;
        foreach (BuildDefinition building in buildings)
        {
            if (searching ? !IsFound(building) : building.Category != category) continue;

            if (previous == null || previous.Category != building.Category || previous.Section != building.Section)
            {
                string title = SectionNames[(int)building.Section];
                if (searching) title = CategoryNames[(int)building.Category] + ", " + title.ToLowerInvariant();
                tiles = Box("tiles");
                list.Add(Text(title, "section-title"));
                list.Add(tiles);
            }

            VisualElement tile = CreateTile(building);
            tiles.Add(tile);
            if (first == null) Mark(first = building, tile[0]);
            previous = building;
        }

        if (first != null) return;
        detailName.text = detailSize.text = detailHint.text = "";
        list.Add(Text(searching
            ? $"No machine is called \"{Search.Query}\", and none makes it."
            : "There are no buildings in this category.", "empty"));
    }

    // By its own name, or by what it makes
    private bool IsFound(BuildDefinition building)
    {
        if (Matches(building.Title, Search.Query)) return true;
        foreach (RecipeBook.Entry entry in book.GetRecipes(building))
            foreach (ResourceAmount output in entry.Recipe.Outputs)
                if (Matches(output.Name, Search.Query)) return true;
        return false;
    }

    private VisualElement CreateTile(BuildDefinition building)
    {
        Button tile = Press("tile", () => Chosen?.Invoke(building),
            Picture(building.Icon, "tile-icon"), Name(building.Title, "tile-name"));
        tile.RegisterCallback<PointerEnterEvent>(_ => Mark(building, tile));
        tile.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button == (int)MouseButton.RightMouse) RecipesWanted?.Invoke(building);
        });
        return Box("tile-cell", tile);
    }

    private void Mark(BuildDefinition building, VisualElement tile)
    {
        marked?.RemoveFromClassList("marked");
        marked = tile;
        marked.AddToClassList("marked");

        // The panel takes the colour of the category
        for (int i = 0; i < CategoryNames.Length; i++)
            root.EnableInClassList("category-" + CategoryNames[i].ToLowerInvariant(), i == (int)building.Category);

        int recipes = book.GetRecipes(building).Count;
        detailName.text = building.Title;
        string power = DescribePower(building.Power);
        detailSize.text = $"{building.Size.x} × {building.Size.y} m" + (power == null ? "" : ", " + power);
        detailHint.text = recipes == 0 ? "No recipe"
            : recipes == 1 ? "Right click for its recipe"
            : $"Right click for its {recipes} recipes";
    }
}
