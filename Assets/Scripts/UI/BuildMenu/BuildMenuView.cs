using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The build menu: the list of buildings, by category or as search results. A category is one long list with a heading
// for every section.
// Which category, section, tier and order a building has is on its definition.
public class BuildMenuView
{
    // In the order of BuildCategory. In lower case they are also the names of the tabs in GameHUD.uxml
    // ("power-tab") and of the colours in GameHUD.uss ("category-power").
    private static readonly string[] CategoryNames = { "Power", "Factory", "Extractor", "Logistics", "Pipes", "Logic", "Sandbox" };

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

    private readonly List<(Label label, int price)> prices = new();
    private bool isSandbox;   // the mode of the factory. Otherwise the sandbox buildings aren't there.
    private (long money, bool isFree)? shownWallet;   // that the prices were coloured for, null = none of them yet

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
            if (definition != null && !definition.IsOld && !versions.Contains(definition)) buildings.Add(definition);
        buildings.Sort(CompareOrder);

        Search = new HUDSearch(root.Q<TextField>("build-search"));
        Search.Changed += Refresh;
        Search.Submitted += ChooseFirst;
        Refresh();
    }

    private static int CompareOrder(BuildDefinition a, BuildDefinition b)
    {
        if (a.Category != b.Category) return a.Category.CompareTo(b.Category);
        if (a.Section != b.Section) return MenuSections.GetOrder(a.Section).CompareTo(MenuSections.GetOrder(b.Section));
        if (a.Tier != b.Tier) return a.Tier.CompareTo(b.Tier);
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
        tabs[(int)BuildCategory.Sandbox].style.display = isSandbox ? DisplayStyle.Flex : DisplayStyle.None;

        list.Clear();
        prices.Clear();
        shownWallet = null;
        list.scrollOffset = Vector2.zero;
        first = null;
        marked = null;

        if (Search.HasQuery) ShowFound();
        else ShowBuildings(buildings.FindAll(building => building.Category == category), building => MenuSections.GetName(building.Section));

        if (first != null) return;
        detailName.text = detailSize.text = detailHint.text = "";
        list.Add(Text(Search.HasQuery
            ? $"No machine is called \"{Search.Query}\", and none makes it."
            : "There are no buildings in this category.", "empty"));
    }

    // First the ones with that name, then the ones that make something with that name
    private void ShowFound()
    {
        ShowBuildings(buildings.FindAll(building => HasFoundName(building) && (isSandbox || !building.IsSandbox)), _ => "Buildings");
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
        Label price = Text(ShortMoney(building.Price), "tile-price");
        prices.Add((price, building.Price));
        Button tile = CreateButton("tile", () => BuildWanted?.Invoke(building),
            Picture(building.Icon, "tile-icon"),
            Name(building.Title, "tile-name"),
            price);
        tile.RegisterCallback<PointerEnterEvent>(_ => Mark(building, tile));
        tile.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button == (int)MouseButton.RightMouse) RecipesWanted?.Invoke(building);
        });
        return tile;
    }

    // Every frame while it is open. What the player can't pay is red.
    public void ShowPrices(Wallet wallet)
    {
        if (shownWallet == (wallet.Money, wallet.IsFree)) return;
        if (isSandbox != wallet.IsFree)
        {
            isSandbox = wallet.IsFree;
            if (!isSandbox && category == BuildCategory.Sandbox) category = BuildCategory.Factory;
            Refresh();
        }
        shownWallet = (wallet.Money, wallet.IsFree);
        foreach ((Label label, int price) in prices)
        {
            label.EnableInClassList("free", wallet.IsFree);
            label.EnableInClassList("too-much", !wallet.CanPay(price));
        }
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
        string pollution = DescribePollution(building);
        detailSize.text = size + (power == null ? "" : ", " + power) + (pollution == null ? "" : ", " + pollution);
        detailHint.text = HUDParts.Tighten(GetHint(building));   // a long one takes two lines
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
