using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The build menu: the list of buildings, by category and section or as search results. There are so many factories that
// every section of those is a page of its own, ordered by tier.
// Which category, section, tier and order a building has is on its definition.
public class BuildMenuView
{
    // In the order of BuildCategory. In lower case they are also the names of the tabs in GameHUD.uxml
    // ("power-tab") and of the colours in GameHUD.uss ("category-power").
    private static readonly string[] CategoryNames = { "Power", "Factory", "Extractor", "Logistics", "Pipes" };

    private const BuildCategory PagedCategory = BuildCategory.Factory;

    public event Action<BuildDefinition> BuildWanted;
    public event Action<BuildDefinition> RecipesWanted;

    public HUDSearch Search { get; }

    private readonly VisualElement root;
    private readonly ScrollView list;
    private readonly Label detailName, detailSize, detailHint;
    private readonly Button[] tabs = new Button[CategoryNames.Length];
    private readonly VisualElement pageRow;
    private readonly Dictionary<BuildSection, Button> pages = new();

    private readonly RecipeBook book;
    private readonly List<BuildDefinition> buildings = new();   // sorted

    private BuildCategory category = BuildCategory.Factory;
    private BuildSection page;         // of the paged category
    private BuildDefinition first;     // what enter picks
    private VisualElement marked;      // the last tile pointed at

    public BuildMenuView(VisualElement root, IReadOnlyList<BuildDefinition> definitions, RecipeBook book)
    {
        this.root = root;
        this.book = book;
        list = root.Q<ScrollView>("build-list");
        pageRow = root.Q("build-pages");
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
        CreatePages();

        Search = new HUDSearch(root.Q<TextField>("build-search"));
        Search.Changed += Refresh;
        Search.Submitted += ChooseFirst;
        Refresh();
    }

    private static int CompareOrder(BuildDefinition a, BuildDefinition b)
    {
        if (a.Category != b.Category) return a.Category.CompareTo(b.Category);
        if (a.Section != b.Section) return MenuSections.GetOrder(a.Section).CompareTo(MenuSections.GetOrder(b.Section));
        if (a.Category == PagedCategory && a.Tier != b.Tier) return a.Tier.CompareTo(b.Tier);
        if (a.MenuOrder != b.MenuOrder) return a.MenuOrder.CompareTo(b.MenuOrder);
        return string.CompareOrdinal(a.Title, b.Title);
    }

    // One button for every section of the paged category
    private void CreatePages()
    {
        foreach (BuildDefinition building in buildings)
        {
            BuildSection section = building.Section;
            if (building.Category != PagedCategory || pages.ContainsKey(section)) continue;
            if (pages.Count == 0) page = section;
            Button button = CreateButton("chip", () => ShowPage(section), Text(MenuSections.GetName(section)));
            pages.Add(section, button);
            pageRow.Add(button);
        }
    }

    private void ShowPage(BuildSection section)
    {
        page = section;
        Refresh();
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

        bool showsPages = !Search.HasQuery && category == PagedCategory;
        pageRow.EnableInClassList("shown", showsPages);
        foreach ((BuildSection section, Button button) in pages) button.EnableInClassList("selected", section == page);

        if (Search.HasQuery) ShowFound();
        else ShowBuildings(buildings.FindAll(building =>
            building.Category == category && (!showsPages || building.Section == page)), GetHeading);

        if (first != null) return;
        detailName.text = detailSize.text = detailHint.text = "";
        list.Add(Text(Search.HasQuery
            ? $"No machine is called \"{Search.Query}\", and none makes it."
            : "There are no buildings in this category.", "empty"));
    }

    // First the ones with that name, then the ones that make something with that name
    private void ShowFound()
    {
        ShowBuildings(buildings.FindAll(HasFoundName), _ => "Buildings");
        ShowBuildings(buildings.FindAll(building => !HasFoundName(building) && MakesFound(building)), _ => $"Makes \"{Search.Query}\"");
    }

    private bool HasFoundName(BuildDefinition building) => Matches(building.Title, Search.Query);

    private bool MakesFound(BuildDefinition building)
    {
        foreach (RecipeBook.Entry entry in book.GetRecipes(building))
            foreach (ResourceAmount output in entry.Recipe.Outputs)
                if (Matches(output.Name, Search.Query)) return true;
        return false;
    }

    private static string GetHeading(BuildDefinition building) =>
        building.Category == PagedCategory ? $"Tier {building.Tier}" : MenuSections.GetName(building.Section);

    // With a new heading wherever that changes
    private void ShowBuildings(List<BuildDefinition> shown, Func<BuildDefinition, string> getHeading)
    {
        VisualElement tiles = null;
        string last = null;
        foreach (BuildDefinition building in shown)
        {
            string heading = getHeading(building);
            if (heading != last)
            {
                tiles = CreateBox("tiles");
                list.Add(Text(heading, "section-title"));
                list.Add(tiles);
                last = heading;
            }

            Button tile = CreateTile(building);
            tiles.Add(CreateBox("tile-cell", tile));
            if (first != null) continue;
            first = building;
            Mark(building, tile);
        }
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
