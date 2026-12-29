using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The sign with what is inside the machine or pipe the player points at, how hot it is, what it does with
// power, and why a machine isn't working
public class InspectView
{
    private const float RefreshTime = 0.2f;

    private readonly VisualElement root;
    private readonly string interactKey;
    private object shown;
    private float nextRefresh;

    public InspectView(VisualElement root, string interactKey)
    {
        this.root = root;
        this.interactKey = interactKey;
    }

    // Pass null for both the build and the pipe to hide it
    public void Show(Build build, Pipe pipe, Weather weather)
    {
        object target = build != null ? build : pipe;
        if (target == shown && (target == null || Time.unscaledTime < nextRefresh)) return;
        shown = target;
        nextRefresh = Time.unscaledTime + RefreshTime;

        root.EnableInClassList("shown", target != null);
        root.Clear();
        if (build != null) Fill(build, weather);
        else if (pipe != null) Fill(pipe);
    }

    private void Fill(Build build, Weather weather)
    {
        root.Add(Text(build.Definition.Title, "inspect-name"));
        BuildStatus status = build.GetStatus(out int slot);
        bool isProblem = status is BuildStatus.TooCold or BuildStatus.TooHot or BuildStatus.OutputFull or BuildStatus.NoPower ||
            (build.Definition.Power.Role == PowerRole.Pole && (build.IsFull || !build.HasSource)) || IsSlow(build);
        root.Add(Text(build.Definition.Power.Role is PowerRole.None or PowerRole.User || build.ActiveRecipe != null
            ? Describe(build, status, slot) : DescribePowerBuilding(build, weather),
            isProblem ? "inspect-state problem" : "inspect-state"));
        AddPower(build);

        RecipeDefinition recipe = build.ActiveRecipe;
        if (recipe == null) return;
        for (int i = 0; i < recipe.Inputs.Length; i++)
            AddLine(build.GetInput(i), recipe.Inputs[i].Resource, build.GetInputCapacity(i), "In");
        for (int i = 0; i < recipe.Outputs.Length; i++)
            AddLine(build.GetOutput(i), recipe.Outputs[i].Resource, build.GetOutputCapacity(i), "Out");
    }

    private void AddPower(Build build)
    {
        PowerDefinition power = build.Definition.Power;
        switch (power.Role)
        {
            case PowerRole.User when power.Power > 0f:
                Add(build.Wires.Count == 0 ? "Not connected" : build.HasSource ? "Uses power" : "No power source",
                    IsSlow(build) ? $"{Power(power.Power * build.Speed)} of {Power(power.Power)}" : Power(power.Power));
                break;
            case PowerRole.Generator:
                Add($"Makes {Power(build.PowerMade)}", build.Wires.Count == 0 ? "Not connected"
                    : build.PowerMade < 0.5f ? $"Can make {Power(power.Power)}"
                    : build.PowerLost >= 0.5f ? $"{Power(build.PowerLost)} is not used" : "All of it is used");
                break;
            case PowerRole.Battery:
                Add($"{Energy(build.Stored)} / {Energy(power.Stores)}",
                    build.Wires.Count == 0 ? "Not connected"
                    : build.PowerFlow >= 0.5f ? $"Charges with {Power(build.PowerFlow)}"
                    : build.PowerFlow <= -0.5f ? $"Gives {Power(-build.PowerFlow)}"
                    : build.Stored >= power.Stores * 0.999f ? "Full"
                    : build.Stored < 1f ? "Empty" : "Not in use");
                break;
            case PowerRole.Pole:
                Add($"Moves {Power(build.PowerPassed)} of {Power(power.Power)}", $"Reaches {power.Range:0} m");
                break;
        }

        // In a chain the others get their power through this one
        if (power.Role != PowerRole.Pole && (build.IsFull || build.PowerPassed >= 0.5f))
            Add($"Passes on {Power(build.PowerPassed)}",
                build.IsFull ? "At its maximum, use a pole" : $"{Power(power.PassesOn)} at most");

        void Add(string title, string detail) => root.Add(Box("inspect-line", Box("inspect-icon power"),
            Box("inspect-texts", Text(title, "inspect-item"), Text(detail, "inspect-amount"))));
    }

    // For buildings that only have to do with power
    private string DescribePowerBuilding(Build build, Weather weather)
    {
        PowerDefinition power = build.Definition.Power;
        if (power.Role == PowerRole.Generator)
            return power.Source switch
            {
                PowerSource.Sun => $"{(weather.Clock.IsNight ? "Night" : weather.Title)}, {weather.Sun:0%} sun",
                PowerSource.Wind => $"{weather.Kind}, {weather.Wind:0%} wind",
                _ => CameraController.IsTopDown ? "Turn it by hand in operate mode" : $"Hold {interactKey} to turn it"
            };

        if (power.Role == PowerRole.Pole)
        {
            if (build.Wires.Count == 0) return "Not connected";
            if (!build.HasSource) return "No power source is connected";
            if (build.IsFull) return "Full. Add a second line or a stronger pole";
        }
        return DescribeWires(power);
    }

    private void Fill(Pipe pipe)
    {
        PipeNetwork network = pipe.Network;
        root.Add(Text(pipe.Definition.DisplayName, "inspect-name"));
        if (network == null) return;

        string length = network.Pipes.Count == 1 ? "1 pipe" : network.Pipes.Count + " joined pipes";
        root.Add(Text(network.Contents.Count == 0 ? length + ", empty" : length, "inspect-state"));
        foreach (NodeState content in network.Contents) AddLine(content, content.Resource, network.Capacity);
    }

    private void AddLine(NodeState content, ResourceDefinition resource, int capacity, string side = null)
    {
        bool isEmpty = content.Amount <= 0;
        float temperature = isEmpty ? resource.Temperature : content.Temperature;
        VisualElement line = Box("inspect-line", Picture(resource.GetIcon(temperature), "inspect-icon"),
            Box("inspect-texts", Text(resource.GetName(temperature), "inspect-item"),
                Text((side == null ? "" : side + "  ") + $"{content.Amount} / {capacity}", "inspect-amount")));
        if (!isEmpty && resource.Kind == ResourceKind.Fluid)
            line.Add(Text(Degrees(temperature), temperature >= Heat.HotFrom ? "inspect-heat hot" : "inspect-heat"));
        root.Add(line);
    }

    private static string Describe(Build build, BuildStatus status, int slot)
    {
        RecipeDefinition recipe = build.ActiveRecipe;
        switch (status)
        {
            case BuildStatus.NoRecipe:
                return build.Definition.Recipes.Length == 0
                    ? "Doesn't do anything yet" : "Starts with whatever it gets first";
            case BuildStatus.MissingInput:
                return "Waiting for " + recipe.Inputs[slot].Name;
            case BuildStatus.TooCold:
                return $"{recipe.Inputs[slot].Resource.DisplayName} is too cold, needs {Degrees(recipe.Inputs[slot].NeedsAbove)}";
            case BuildStatus.TooHot:
                return $"{recipe.Inputs[slot].Resource.DisplayName} is too hot, waiting for {Degrees(recipe.Inputs[slot].NeedsBelow)}";
            case BuildStatus.NoPower:
                return build.Wires.Count == 0 ? "Needs a wire to a power source"
                    : !build.HasSource ? "Its wires don't lead to a power source"
                    : build.BlockedBy != null ? $"Not enough power gets through the {build.BlockedBy.Definition.Title}"
                    : "No power left, machines closer to the source get it first";
            case BuildStatus.OutputFull:
                return $"No room for more {recipe.Outputs[slot].Name}";
            default:
                return !IsSlow(build) ? "Working"
                    : $"Only {build.Speed:0%} speed, " + (build.BlockedBy != null
                        ? $"no more power gets through the {build.BlockedBy.Definition.Title}" : "there is too little power");
        }
    }

    private static bool IsSlow(Build build) => build.NeedsPower && build.Speed < 0.985f &&
        build.GetStatus(out _) == BuildStatus.Working;
}
