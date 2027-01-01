using UnityEngine;

// The screen that every machine can have: what it does, how far it is, its power, what is in it and what is wrong
public class MachinePage : ScreenPage
{
    private readonly Build build;

    public MachinePage(Build build) => this.build = build;

    protected override void Draw()
    {
        int width = Canvas.Width - Margin * 2;
        int y = Header(build.Definition.Title);
        if (!build.IsOn)
        {
            Canvas.Text(Canvas.Width / 2, Canvas.Height / 2 - 7, "Switched off", Look.Dim, 2, TextSide.Middle);
            return;
        }

        bool hasProblem = InspectTexts.HasProblem(build) || build.GetStatus(out _) == BuildStatus.MissingInput;
        y = Canvas.Paragraph(Margin, y, width, GetState(), hasProblem ? Look.Warning : Look.Good) + 2;

        RecipeDefinition recipe = build.ActiveRecipe;
        if (recipe != null && build.Task is not { RunsRecipe: false })
        {
            Bar(Margin, y, width, 9, build.ProductionProgress, Look.Value);
            y += 14;
        }

        y = DrawPower(y, width);
        recipe = build.PortRecipe;
        if (recipe == null) return;
        for (int i = 0; i < recipe.Inputs.Length; i++)
            y = DrawContent(y, width, "In", build.GetInput(i), recipe.Inputs[i].Resource, build.GetInputCapacity(i));
        for (int i = 0; i < recipe.Outputs.Length; i++)
            y = DrawContent(y, width, "Out", build.GetOutput(i), recipe.Outputs[i].Resource, build.GetOutputCapacity(i));
    }

    private string GetState() => build.IsGenerator && build.ActiveRecipe == null
        ? build.PowerMade > 0f ? "Makes power" : "Stands still"
        : InspectTexts.GetState(build, null, "");

    private int DrawPower(int y, int width)
    {
        PowerDefinition power = build.Definition.Power;
        switch (power.Role)
        {
            case PowerRole.Generator:
                return Row(Margin, y, width, "Makes", HUDTexts.Power(build.PowerMade));
            case PowerRole.Battery:
                return Row(Margin, y, width, "Charge", $"{HUDTexts.Energy(build.Stored)} / {HUDTexts.Energy(power.Stores)}");
            case PowerRole.Consumer when build.NeedsPower:
                bool isDry = !build.HasPower;
                return Row(Margin, y, width, "Uses", isDry ? "No power" : InspectTexts.GetUse(build), isDry ? Look.Danger : Look.Value);
            default:
                return y;
        }
    }

    private int DrawContent(int y, int width, string side, NodeState content, ResourceDefinition resource, int capacity)
    {
        if (y + LineHeight > Canvas.Height) return y;
        bool isEmpty = content.Amount <= 0;
        if (!isEmpty) resource = content.Resource;   // it can still be from the last recipe
        string name = resource.GetName(isEmpty ? resource.Temperature : content.Temperature);
        string amount = $"{content.Amount}/{capacity}";
        if (!isEmpty && resource.Kind == ResourceKind.Fluid) amount = $"{HUDTexts.Degrees(content.Temperature)}  {amount}";
        return Row(Margin, y, width, $"{side}  {name}", amount, isEmpty && side == "In" ? Look.Warning : Look.Value);
    }
}
