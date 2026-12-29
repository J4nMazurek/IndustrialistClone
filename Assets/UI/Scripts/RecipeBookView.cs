using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The recipe book: every item on the left, and a page with how to make and use the chosen one.
// Also keeps the pinned recipes that stay on screen.
public class RecipeBookView
{
    private const int ColumnCount = 3;
    private const int MaxPins = 4;
    private const float ItemHeight = 33f, GroupTitleHeight = 29f;   // as in the style sheet
    private const float ArrowDepth = 20f;

    private readonly RecipeBook book;
    private readonly VisualElement itemList, trailRow, pageBody, pinList;
    private readonly ScrollView page;
    private readonly Dictionary<ResourceDefinition, Button> itemButtons = new();
    private readonly List<ScriptableObject> trail = new();   // resources and buildings, the last one is open
    private readonly List<RecipeBook.Entry> pins = new();
    private ResourceDefinition first;   // what enter opens

    public HUDSearch Search { get; }
    public VisualElement Pins => pinList;

    public event Action<BuildDefinition> BuildWanted;
    public event Action OpenWanted;   // a pinned recipe was clicked

    public RecipeBookView(VisualElement root, VisualElement pinList, RecipeBook book)
    {
        this.book = book;
        this.pinList = pinList;
        itemList = root.Q("item-list");
        page = root.Q<ScrollView>("recipe-page");
        trailRow = root.Q("trail");
        pageBody = root.Q("page-body");

        Search = new HUDSearch(root.Q<TextField>("recipe-search"));
        Search.Changed += RefreshItems;
        Search.Submitted += () =>
        {
            if (Search.Query.Length == 0 || first == null) return;
            ResourceDefinition found = first;
            Search.Set("");
            OpenFresh(found);
        };
        Search.ErasedEmpty += () =>
        {
            if (trail.Count > 1) GoBackTo(trail.Count - 2);
        };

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
        if (visited >= 0) trail.RemoveRange(visited + 1, trail.Count - visited - 1);
        else trail.Add(subject);
        TurnPage();
    }

    private void GoBackTo(int index)
    {
        trail.RemoveRange(index + 1, trail.Count - index - 1);
        TurnPage();
    }

    private void TurnPage()
    {
        RefreshPage();
        MarkItem();
        page.scrollOffset = Vector2.zero;
        PlayFrom(pageBody, "turning");
    }

    private void RefreshItems()
    {
        itemList.Clear();
        itemButtons.Clear();
        first = null;

        // Fill the columns evenly, and keep a title together with its first item
        float total = 0f;
        List<ResourceDefinition> found = new();
        foreach (ResourceDefinition resource in book.Resources)
        {
            if (!Matches(resource.DisplayName, Search.Query) &&
                !Matches(resource.HotName ?? "", Search.Query)) continue;
            total += found.Count == 0 || found[^1].Group != resource.Group ? ItemHeight + GroupTitleHeight : ItemHeight;
            found.Add(resource);
        }

        float columnHeight = Mathf.Max(total / ColumnCount + 1.1f * ItemHeight, 10f * ItemHeight);
        VisualElement column = null;
        float used = 0f;
        for (int i = 0; i < found.Count; i++)
        {
            ResourceDefinition resource = found[i];
            bool startsGroup = i == 0 || found[i - 1].Group != resource.Group;
            float height = startsGroup ? ItemHeight + GroupTitleHeight : ItemHeight;
            if (column == null || (used + height > columnHeight && itemList.childCount < ColumnCount))
            {
                itemList.Add(column = Box("item-column"));
                used = 0f;
            }
            used += height;

            if (startsGroup) column.Add(Text(resource.Group.ToString(), "group-title"));
            Button button = Press("item", () => OpenFresh(resource),
                Picture(resource.Icon, "item-icon"), Name(resource.DisplayName, "item-name"));
            itemButtons[resource] = button;
            column.Add(button);
        }

        if (found.Count > 0) first = found[0];
        else itemList.Add(Text($"No item is called \"{Search.Query}\".", "empty"));
        MarkItem();
    }

    private void MarkItem()
    {
        foreach ((ResourceDefinition resource, Button button) in itemButtons)
            button.EnableInClassList("selected", trail.Count > 0 && trail[^1] == resource);
    }

    private void RefreshPage()
    {
        trailRow.Clear();
        pageBody.Clear();
        if (trail.Count == 0) return;

        for (int i = 0; i < trail.Count - 1; i++)
        {
            int index = i;
            trailRow.Add(Press("trail-step", () => GoBackTo(index), Text(GetTitle(trail[i]))));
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
            AddRecipes("How to make it", book.GetMakers(resource), resource, "No machine makes this yet.");
            AddRecipes("What it's used for", book.GetUsers(resource), resource, "No machine uses this yet.");
        }
    }

    private static string GetTitle(ScriptableObject subject) =>
        subject is BuildDefinition machine ? machine.Title : ((ResourceDefinition)subject).DisplayName;

    private void AddPageTitle(Sprite icon, string title) =>
        pageBody.Add(Box("page-title", Picture(icon, "page-icon"), Text(title, "page-name")));

    private void AddRecipes(string title, List<RecipeBook.Entry> recipes, ResourceDefinition subject, string ifNone)
    {
        pageBody.Add(Text(title, "page-heading"));
        foreach (RecipeBook.Entry entry in recipes) pageBody.Add(CreateRecipe(entry, subject));
        if (recipes.Count == 0) pageBody.Add(Text(ifNone, "empty"));
    }

    private VisualElement CreateRecipe(RecipeBook.Entry entry, ResourceDefinition subject)
    {
        VisualElement inputs = Box("inputs"), outputs = Box("outputs");
        foreach (ResourceAmount input in entry.Recipe.Inputs) inputs.Add(CreateAmount(input, entry.Recipe, subject, false));
        foreach (ResourceAmount output in entry.Recipe.Outputs) outputs.Add(CreateAmount(output, entry.Recipe, subject, true));
        if (inputs.childCount == 0) inputs.Add(Text("From the ground", "nothing"));
        if (outputs.childCount == 0)
            outputs.Add(Text(entry.Machine.Power.Role == PowerRole.Generator
                ? Power(entry.Machine.Power.Power) : "Nothing", "nothing"));

        Button machine = Press("machine", () => Follow(entry.Machine), Picture(entry.Machine.Icon, "machine-icon"),
            Name(entry.Machine.Title, "machine-name"), Text(Number(entry.Recipe.Duration) + " s", "machine-time"));
        if (entry.Machine.Power.Role == PowerRole.User && entry.Machine.Power.Power > 0f)
            machine.Add(Text(Power(entry.Machine.Power.Power), "machine-power"));
        machine.generateVisualContent += DrawArrow;

        bool isPinned = pins.Contains(entry);
        Button pin = Press(isPinned ? "pin selected" : "pin", () => TogglePin(entry), Text(isPinned ? "Pinned" : "Pin"));
        Button build = Press("build", () => BuildWanted?.Invoke(entry.Machine), Text("Build"));
        return Box("recipe", inputs, machine, outputs, Box("actions", build, pin));
    }

    private Button CreateAmount(ResourceAmount amount, RecipeDefinition recipe, ResourceDefinition subject, bool isOutput)
    {
        ResourceDefinition resource = amount.Resource;
        Button button = Press(resource == subject ? "amount subject" : "amount", () => Follow(resource),
            Box("amount-top", Picture(amount.Icon, "amount-icon"), Text(amount.Amount.ToString(), "amount-number")),
            Name(amount.Name, "amount-name"),
            Text(Rate(amount.Amount / recipe.Duration), "amount-rate"));
        string heat = GetHeat(amount, isOutput);
        bool isHot = amount.TypicalTemperature >= Heat.HotFrom;
        if (heat != null) button.Add(Name(heat, isHot ? "amount-heat hot" : "amount-heat"));
        return button;
    }

    // What an input has to be, or what an output comes out at. Null if there is nothing to say.
    private static string GetHeat(ResourceAmount amount, bool isOutput)
    {
        if (amount.Resource.Kind != ResourceKind.Fluid) return null;
        if (isOutput)
            return amount.IsHeated
                ? $"+{Number(amount.HeatsBy.x)}–{Degrees(amount.HeatsBy.y)}\nmax {Degrees(amount.Temperature)}"
                : Degrees(amount.TypicalTemperature);
        if (amount.NeedsAbove != 0f) return "above " + Degrees(amount.NeedsAbove);
        return amount.NeedsBelow != 0f ? "below " + Degrees(amount.NeedsBelow) : null;
    }

    // The black arrow behind the machine, from what goes in to what comes out
    private static void DrawArrow(MeshGenerationContext context)
    {
        float width = context.visualElement.layout.width, height = context.visualElement.layout.height;
        Painter2D painter = context.painter2D;
        painter.fillColor = context.visualElement.resolvedStyle.borderLeftColor;
        painter.BeginPath();
        painter.MoveTo(Vector2.zero);
        painter.LineTo(new Vector2(width - ArrowDepth, 0f));
        painter.LineTo(new Vector2(width, height * 0.5f));
        painter.LineTo(new Vector2(width - ArrowDepth, height));
        painter.LineTo(new Vector2(0f, height));
        painter.LineTo(new Vector2(ArrowDepth, height * 0.5f));
        painter.ClosePath();
        painter.Fill();
    }

    private void TogglePin(RecipeBook.Entry entry)
    {
        if (!pins.Remove(entry))
        {
            if (pins.Count == MaxPins) pins.RemoveAt(0);
            pins.Add(entry);
        }
        RefreshPins(pins.Contains(entry) ? entry : null);
        RefreshPage();
    }

    private void RefreshPins(RecipeBook.Entry added)
    {
        pinList.Clear();
        foreach (RecipeBook.Entry entry in pins)
        {
            VisualElement card = CreatePin(entry);
            pinList.Add(card);
            if (entry == added) PlayFrom(card, "dropping");
        }
    }

    private VisualElement CreatePin(RecipeBook.Entry entry)
    {
        Button card = Press("pinned", () =>
        {
            OpenFresh(entry.Machine);
            OpenWanted?.Invoke();
        }, Box("pinned-top", Text(entry.Machine.Title, "pinned-name"), Text(Number(entry.Recipe.Duration) + " s", "pinned-time")));

        foreach (ResourceAmount input in entry.Recipe.Inputs) card.Add(CreatePinLine(input, entry.Recipe));
        if (entry.Recipe.Outputs.Length > 0) card.Add(Box("pinned-rule"));
        foreach (ResourceAmount output in entry.Recipe.Outputs) card.Add(CreatePinLine(output, entry.Recipe));
        return Box("pinned-holder", card, Press("unpin", () => TogglePin(entry), Text("×")));
    }

    private static VisualElement CreatePinLine(ResourceAmount amount, RecipeDefinition recipe) =>
        Box("pinned-line", Picture(amount.Icon, "pinned-icon"),
            Text(amount.Amount + " " + amount.Name, "pinned-item"),
            Text(Rate(amount.Amount / recipe.Duration), "pinned-rate"));
}
