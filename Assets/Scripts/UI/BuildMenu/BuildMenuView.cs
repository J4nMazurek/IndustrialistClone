using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The build menu: the list of buildings, by category and section or as search results.
// Which category, section and order a building has is on its definition.
public class BuildMenuView
{
    // In the order of BuildCategory. In lower case they are also the names of the tabs in GameHUD.uxml
    // ("power-tab") and of the colours in GameHUD.uss ("category-power").
    private static readonly string[] CategoryNames = { "Power", "Factory", "Extractor", "Logistics", "Pipes" };

    // In the order of BuildSection
    private static readonly string[] SectionNames = { "Tier 1", "Tier 2", "Storage", "Power lines", "Depots", "Junctions", "Fixtures" };

    public event Action<BuildDefinition> BuildWanted;
    public event Action<BuildDefinition> RecipesWanted;

    public HUDSearch Search { get; }

    private readonly VisualElement root;
    private readonly ScrollView list;
    private readonly Label detailName, detailSize, detailHint;
    private readonly Button[] tabs = new Button[CategoryNames.Length];

    private readonly RecipeBook book;
    private readonly List<BuildDefinition> buildings = new();   // sorted

    private BuildCategory category = BuildCategory.Factory;
    private BuildDefinition first;     // what enter picks
    private VisualElement marked;      // the last tile pointed at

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
            BuildCategory tabCategory = (BuildCategory)i;
            tabs[i] = root.Q<Button>(CategoryNames[i].ToLowerInvariant() + "-tab");
            tabs[i].clicked += () => ShowCategory(tabCategory);
        }

        // The other versions of a fixture come with the first one
        HashSet<BuildDefinition> versions = new();
        foreach (BuildDefinition definition in definitions)
            if (definition != null) versions.UnionWith(definition.Fixture.Versions);
        foreach (BuildDefinition definition in definitions)
            if (definition != null && !versions.Contains(definition)) buildings.Add(definition);
        buildings.Sort(CompareOrder);

        Search = new HUDSearch(root.Q<TextField>("build-search"));
        Search.Changed += Refresh;
        Search.Submitted += ChooseFirst;
        Refresh();
    }

    private static int CompareOrder(BuildDefinition a, BuildDefinition b)
    {
        if (a.Category != b.Category) return a.Category.CompareTo(b.Category);
        if (a.Section != b.Section) return a.Section.CompareTo(b.Section);
        if (a.MenuOrder != b.MenuOrder) return a.MenuOrder.CompareTo(b.MenuOrder);
        return string.CompareOrdinal(a.Title, b.Title);
    }

    private void ShowCategory(BuildCategory newCategory)
    {
        category = newCategory;
        if (Search.HasQuery) Search.Clear();   // refreshes too
        else Refresh();
    }

    private void ChooseFirst()
    {
        if (Search.HasQuery && first != null) BuildWanted?.Invoke(first);
    }

    private void Refresh()
    {
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].EnableInClassList("selected", !Search.HasQuery && i == (int)category);

        list.Clear();
        list.scrollOffset = Vector2.zero;
        first = null;
        marked = null;

        // The buildings are sorted, so a new section starts wherever the category or the section changes
        VisualElement tiles = null;
        BuildDefinition previous = null;
        foreach (BuildDefinition building in buildings)
        {
            if (Search.HasQuery ? !IsFound(building) : building.Category != category) continue;

            bool startsSection = previous == null ||
                previous.Category != building.Category || previous.Section != building.Section;
            if (startsSection) tiles = AddSection(building);
            previous = building;

            Button tile = CreateTile(building);
            tiles.Add(CreateBox("tile-cell", tile));
            if (first != null) continue;
            first = building;
            Mark(building, tile);
        }

        if (first != null) return;
        detailName.text = detailSize.text = detailHint.text = "";
        list.Add(Text(Search.HasQuery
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

    // Returns the box for its tiles
    private VisualElement AddSection(BuildDefinition building)
    {
        string title = SectionNames[(int)building.Section];
        if (Search.HasQuery) title = CategoryNames[(int)building.Category] + ", " + title.ToLowerInvariant();

        VisualElement tiles = CreateBox("tiles");
        list.Add(Text(title, "section-title"));
        list.Add(tiles);
        return tiles;
    }

    private Button CreateTile(BuildDefinition building)
    {
        Button tile = CreateButton("tile", () => BuildWanted?.Invoke(building),
            Picture(building.Icon, "tile-icon"),
            Name(building.Title, "tile-name"));
        tile.RegisterCallback<PointerEnterEvent>(_ => Mark(building, tile));
        tile.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button == (int)MouseButton.RightMouse) RecipesWanted?.Invoke(building);
        });
        return tile;
    }

    private void Mark(BuildDefinition building, VisualElement tile)
    {
        marked?.RemoveFromClassList("marked");
        marked = tile;
        marked.AddToClassList("marked");

        // The panel takes the colour of the category
        for (int i = 0; i < CategoryNames.Length; i++)
            root.EnableInClassList("category-" + CategoryNames[i].ToLowerInvariant(), i == (int)building.Category);

        string size = $"{building.Size.x} × {building.Size.y} m";
        string power = DescribePower(building.Power);
        detailName.text = building.Title;
        detailSize.text = power == null ? size : size + ", " + power;
        detailHint.text = GetHint(building);
    }

    private string GetHint(BuildDefinition building)
    {
        bool hasDescription = !string.IsNullOrEmpty(building.Description);
        int recipes = book.GetRecipes(building).Count;
        if (recipes == 0)
        {
            if (hasDescription) return building.Description;
            return building.IsJunction ? "Lets two pipes cross without joining them" : TaskTexts.Describe(building) ?? "No recipe";
        }
        string hint = recipes == 1 ? "Right click for its recipe" : $"Right click for its {recipes} recipes";
        return hasDescription ? $"{building.Description}. {hint}" : hint;
    }
}
