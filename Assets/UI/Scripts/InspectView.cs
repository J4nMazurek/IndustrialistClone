using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;

// The sign with what is inside the machine or pipe the player points at, how hot it is, and why a
// machine isn't working
public class InspectView
{
    private const float RefreshTime = 0.2f;

    private readonly VisualElement root;
    private object shown;
    private float nextRefresh;

    public InspectView(VisualElement root) => this.root = root;

    // Pass null twice to hide it
    public void Show(Build build, Pipe pipe)
    {
        object target = build != null ? build : pipe;
        if (target == shown && (target == null || Time.unscaledTime < nextRefresh)) return;
        shown = target;
        nextRefresh = Time.unscaledTime + RefreshTime;

        root.EnableInClassList("shown", target != null);
        root.Clear();
        if (build != null) Fill(build);
        else if (pipe != null) Fill(pipe);
    }

    private void Fill(Build build)
    {
        root.Add(Text(build.Definition.Title, "inspect-name"));
        BuildStatus status = build.GetStatus(out int slot);
        bool isProblem = status is BuildStatus.TooCold or BuildStatus.TooHot or BuildStatus.OutputFull;
        root.Add(Text(Describe(build, status, slot), isProblem ? "inspect-state problem" : "inspect-state"));

        RecipeDefinition recipe = build.ActiveRecipe;
        if (recipe == null) return;
        for (int i = 0; i < recipe.Inputs.Length; i++)
            AddLine(build.GetInput(i), recipe.Inputs[i].Resource, build.GetInputCapacity(i), "In");
        for (int i = 0; i < recipe.Outputs.Length; i++)
            AddLine(build.GetOutput(i), recipe.Outputs[i].Resource, build.GetOutputCapacity(i), "Out");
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
            case BuildStatus.OutputFull:
                return $"No room for more {recipe.Outputs[slot].Name}";
            default:
                return "Working";
        }
    }
}
