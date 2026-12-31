using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static HUDParts;
using static HUDTexts;

// The sign with what is inside the machine or pipe the player points at, how hot it is, what it does with
// power, and why a machine isn't working. The sentences are in InspectTexts.
public class InspectView
{
    private const int MostKinds = 6;   // more would make the sign too high

    private readonly VisualElement root;
    private readonly string interactKey;
    private readonly Func<NodeColor, Color32> getPowerColor;
    private object shown;        // a Build or a Pipe, null = the sign is hidden
    private float nextRefresh;   // in Time.unscaledTime

    public InspectView(VisualElement root, string interactKey, Func<NodeColor, Color32> getPowerColor)
    {
        this.root = root;
        this.interactKey = interactKey;
        this.getPowerColor = getPowerColor;
    }

    // Pass null for both the build and the pipe to hide it.
    public void Show(Build build, Pipe pipe, Weather weather, float refreshTime)
    {
        object target = build != null ? build : pipe;
        bool isUpToDate = target == null || Time.unscaledTime < nextRefresh;
        if (target == shown && isUpToDate) return;
        shown = target;
        nextRefresh = Time.unscaledTime + refreshTime;

        root.EnableInClassList("shown", target != null);
        root.Clear();
        if (build != null) AddBuild(build, weather);
        else if (pipe != null) AddPipe(pipe);
    }

    private void AddBuild(Build build, Weather weather)
    {
        root.Add(Text(build.Definition.Title, "inspect-name"));
        root.Add(Text(InspectTexts.GetState(build, weather, interactKey),
            InspectTexts.HasProblem(build) ? "inspect-state problem" : "inspect-state"));
        if (build.Definition.HasChoice)
            AddChoice(build.Choice, build.Choice != null && build.Task is DispenserTask dispenser ? dispenser.Temperature : GameRules.Heat.Surroundings);
        AddPower(build);
        if (build.Task != null) AddTask(build.Task);
        if (build.Junction != null) AddJunction(build.Junction);
        if (build.Fixture != null) AddFixture(build);
        if (build.ActiveRecipe != null) AddRecipe(build, build.ActiveRecipe);
        if (build.Definition.Pollution != 0f) AddPollution(build);
    }

    private void AddPollution(Build build)
    {
        float now = build.Pollution, full = build.Definition.Pollution;
        string detail = Mathf.Approximately(now, full) ? "Pollution" : $"Pollution, {Change(full)} at full speed";
        root.Add(CreateBox("inspect-line",
            CreateBox("inspect-icon " + (full > 0f ? "pollutes" : "cleans")),
            CreateBox("inspect-texts", Text(Change(now), "inspect-item"), Text(detail, "inspect-amount"))));
    }

    private void AddChoice(ResourceDefinition choice, float temperature)
    {
        string how = CameraController.IsTopDown ? "Click it" : $"Press {interactKey}";
        root.Add(CreateBox("inspect-line",
            choice != null ? Picture(choice.GetIcon(temperature), "inspect-icon") : CreateBox("inspect-icon nothing-picked"),
            CreateBox("inspect-texts",
                Text(choice != null ? choice.GetName(temperature) : "Nothing picked", "inspect-item"),
                Text(how + (choice != null ? " to pick something else" : " to pick something"), "inspect-amount"))));
    }

    // What is in a building that stores, sells or burns things
    private void AddTask(BuildTask task)
    {
        switch (task)
        {
            case StorageTask storage when storage.Content.Amount > 0:
                AddContent(storage.Content, storage.Content.Resource, storage.Capacity);
                break;
            case WarehouseTask warehouse:
                AddMixed(warehouse.Stock.Contents, warehouse.GetAmount);
                break;
            case DepotTask depot:
                AddMixed(depot.Load.Contents, depot.Load.GetAmount);
                break;
            case IncineratorTask incinerator:
                AddMixed(incinerator.Waiting.Contents, incinerator.Waiting.GetAmount);
                break;
        }
    }

    // Things that share the same room, so each only has an amount
    private void AddMixed(IReadOnlyList<NodeState> contents, Func<ResourceDefinition, int> getAmount)
    {
        for (int i = 0; i < contents.Count && i < MostKinds; i++)
        {
            ResourceDefinition resource = contents[i].Resource;
            root.Add(CreateBox("inspect-line",
                Picture(resource.GetIcon(contents[i].Temperature), "inspect-icon"),
                CreateBox("inspect-texts",
                    Text(resource.GetName(contents[i].Temperature), "inspect-item"),
                    Text(Count(getAmount(resource)), "inspect-amount"))));
        }
        if (contents.Count > MostKinds) root.Add(Text($"And {contents.Count - MostKinds} more kinds", "inspect-amount"));
    }

    private void AddPower(Build build)
    {
        PowerDefinition power = build.Definition.Power;
        switch (power.Role)
        {
            case PowerRole.Consumer when power.Kilowatts > 0f:
                AddPowerLine(InspectTexts.GetConnection(build), InspectTexts.GetUse(build));
                break;
            case PowerRole.Generator:
                AddPowerLine($"Makes {Power(build.PowerMade)}", InspectTexts.GetGeneratorUse(build));
                break;
            case PowerRole.Battery:
                PowerNode node = build.PowerNodes[0];
                AddPowerLine($"{Energy(build.Stored)} / {Energy(power.Stores)}", InspectTexts.GetBatteryUse(build));
                AddPowerLine($"{Power(node.Arrives)} in, {Power(node.Leaves)} out", $"{Power(power.Kilowatts)} at most");
                break;
            case PowerRole.Pole:
                foreach (PowerNode part in build.PowerNodes)
                    AddPowerLine(InspectTexts.GetNodeFlow(part), InspectTexts.GetNodeState(part), part.Color);
                break;
        }
    }

    private void AddPowerLine(string title, string detail, NodeColor color = NodeColor.None)
    {
        VisualElement icon = CreateBox("inspect-icon power");
        if (color != NodeColor.None) icon.style.unityBackgroundImageTintColor = (Color)getPowerColor(color);
        root.Add(CreateBox("inspect-line", icon,
            CreateBox("inspect-texts", Text(title, "inspect-item"), Text(detail, "inspect-amount"))));
    }

    private void AddRecipe(Build build, RecipeDefinition recipe)
    {
        for (int i = 0; i < recipe.Inputs.Length; i++)
            AddContent(build.GetInput(i), recipe.Inputs[i].Resource, build.GetInputCapacity(i), "In  ");
        for (int i = 0; i < recipe.Outputs.Length; i++)
            AddContent(build.GetOutput(i), recipe.Outputs[i].Resource, build.GetOutputCapacity(i), "Out  ");
    }

    // What is in each of the two lines. Its pipes share that, and a line can come through twice.
    private void AddJunction(Junction junction)
    {
        PipeNetwork last = null;
        foreach (Pipe pipe in junction.Pipes)
        {
            if (pipe.Network == null || pipe.Network == last) continue;
            last = pipe.Network;
            AddContents(last);
        }
    }

    // How much goes through it, and what the line in front of it holds
    private void AddFixture(Build build)
    {
        foreach (string flow in FixtureTexts.GetFlows(build))
            root.Add(CreateBox("inspect-line", Text(flow, "inspect-item")));
        PipeNetwork network = build.Fixture.Pipes[0].Network;
        if (network != null) AddContents(network);
    }

    private void AddPipe(Pipe pipe)
    {
        PipeNetwork network = pipe.Network;
        root.Add(Text(pipe.Definition.DisplayName, "inspect-name"));
        if (network == null) return;

        root.Add(Text(InspectTexts.GetState(network), "inspect-state"));
        AddContents(network);
    }

    private void AddContents(PipeNetwork network)
    {
        foreach (NodeState content in network.Contents)
            AddContent(content, content.Resource, network.Capacity);
    }

    private void AddContent(NodeState content, ResourceDefinition resource, int capacity, string side = "")
    {
        bool isEmpty = content.Amount <= 0;
        float temperature = isEmpty ? resource.Temperature : content.Temperature;

        VisualElement line = CreateBox("inspect-line",
            Picture(resource.GetIcon(temperature), "inspect-icon"),
            CreateBox("inspect-texts",
                Text(resource.GetName(temperature), "inspect-item"),
                Text($"{side}{Count(content.Amount)} / {Count(capacity)}", "inspect-amount")));

        bool isHot = temperature >= GameRules.Heat.HotFrom;
        if (!isEmpty && resource.Kind == ResourceKind.Fluid)
            line.Add(Text(Degrees(temperature), isHot ? "inspect-heat hot" : "inspect-heat"));
        root.Add(line);
    }
}
