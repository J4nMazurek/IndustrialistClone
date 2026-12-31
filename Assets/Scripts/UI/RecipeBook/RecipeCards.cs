using System;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// Makes the cards on a page of the recipe book: what goes in, the machine on an arrow, and what comes out.
public class RecipeCards
{
    // How deep the point of the arrow is. The padding of .machine in GameHUD.uss leaves room for it.
    private const float ArrowDepth = 20f;

    public event Action<ScriptableObject> ThingClicked;   // a resource or a machine
    public event Action<BuildDefinition> BuildWanted;
    public event Action<RecipeBook.Entry> PinClicked;

    // subject is the resource the page is about, it stands out on the card. Can be null.
    public VisualElement Create(RecipeBook.Entry entry, ResourceDefinition subject, bool isPinned)
    {
        BuildDefinition machine = entry.Machine;
        RecipeDefinition recipe = entry.Recipe;
        PowerDefinition power = machine.Power;

        VisualElement inputs = CreateBox("inputs");
        foreach (ResourceAmount input in recipe.Inputs)
            inputs.Add(CreateAmount(input, recipe, subject, GetNeededHeat(input)));
        if (inputs.childCount == 0) inputs.Add(Text("From the ground", "nothing"));

        VisualElement outputs = CreateBox("outputs");
        foreach (ResourceAmount output in recipe.Outputs)
            outputs.Add(CreateAmount(output, recipe, subject, GetHeatAfter(output)));
        if (outputs.childCount == 0)
            outputs.Add(Text(GetGain(machine), "nothing"));

        Button arrow = CreateButton("machine", () => ThingClicked?.Invoke(machine),
            Picture(machine.Icon, "machine-icon"),
            Name(machine.Title, "machine-name"),
            Text(Number(recipe.Duration) + " s", "machine-time"));
        if (power.Role == PowerRole.Consumer && power.Kilowatts > 0f) arrow.Add(Text(Power(power.Kilowatts), "machine-power"));
        arrow.generateVisualContent += DrawArrow;

        Button build = CreateButton("build", () => BuildWanted?.Invoke(machine), Text("Build"));
        Button pin = CreateButton(isPinned ? "pin selected" : "pin", () => PinClicked?.Invoke(entry),
            Text(isPinned ? "Pinned" : "Pin"));
        return CreateBox("recipe", inputs, arrow, outputs, CreateBox("actions", build, pin));
    }

    private Button CreateAmount(ResourceAmount amount, RecipeDefinition recipe, ResourceDefinition subject, string heat)
    {
        ResourceDefinition resource = amount.Resource;
        Button button = CreateButton(resource == subject ? "amount subject" : "amount", () => ThingClicked?.Invoke(resource),
            CreateBox("amount-top",
                Picture(amount.Icon, "amount-icon"),
                Text(amount.Amount.ToString(), "amount-number")),
            Name(amount.Name, "amount-name"),
            Text(Rate(amount.Amount / recipe.Duration), "amount-rate"));

        bool isHot = amount.TypicalTemperature >= GameRules.Heat.HotFrom;
        if (heat != null) button.Add(Name(heat, isHot ? "amount-heat hot" : "amount-heat"));
        return button;
    }

    // What a recipe without outputs is good for
    private static string GetGain(BuildDefinition machine)
    {
        if (machine.Task is LaunchTaskDefinition launch) return Money(launch.Settings.Pay.Pays);
        return machine.Power.Role == PowerRole.Generator ? Power(machine.Power.Kilowatts) : "Nothing";
    }

    // What an input has to be. Null if it doesn't matter.
    private static string GetNeededHeat(ResourceAmount input)
    {
        if (input.Resource.Kind != ResourceKind.Fluid) return null;
        if (input.NeedsAbove != 0f) return "above " + Degrees(input.NeedsAbove);
        return input.NeedsBelow != 0f ? "below " + Degrees(input.NeedsBelow) : null;
    }

    // What an output comes out at. Null for items.
    private static string GetHeatAfter(ResourceAmount output)
    {
        if (output.Resource.Kind != ResourceKind.Fluid) return null;
        return output.IsHeated
            ? $"+{Number(output.HeatsBy.x)}–{Degrees(output.HeatsBy.y)}\nmax {Degrees(output.Temperature)}"
            : Degrees(output.TypicalTemperature);
    }

    // The black arrow behind the machine, from what goes in to what comes out
    private static void DrawArrow(MeshGenerationContext context)
    {
        VisualElement element = context.visualElement;
        float width = element.layout.width;
        float height = element.layout.height;

        Painter2D painter = context.painter2D;
        painter.fillColor = element.resolvedStyle.borderLeftColor;   // so the style sheet decides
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
}
