using System;
using UnityEngine;

// Puts on the ControlBoard of a building what every building of its kind has: on and off, its status, how full it is
// and its power. What only one kind of task has, the task adds itself (BuildTask.AddTo).
// The keys never change, because saved factories will use them. Add new ones instead.
public static class BuildSignals
{
    public const string On = "On", Open = "Open", Limit = "Limit", Choice = "Choice", Mode = "Mode", Recipe = "Recipe";

    // In the order of BuildStatus
    private static readonly string[] statusNames =
        { "Has no recipe", "Works", "Ready", "Waits for something", "Too cold", "Too hot", "Output is full", "No power", "Off", "Wrong mode" };

    public static ControlBoard CreateBoard(Build build)
    {
        ControlBoard board = new();
        if (build.CanSwitch) board.AddOnOff(On, "On", () => build.IsOn, isOn => build.IsOn = isOn);
        if (build.Definition.HasChoice) AddChoice(board, build);
        if (build.CanChooseRecipe) AddRecipeChoice(board, build);
        if (build.IsMachine && build.Task is not { TellsStatus: false }) AddStatus(board, build);
        if (build.Definition.Recipes.Length > 0) AddRecipe(board, build);
        AddPower(board, build);
        if (build.ThrowsAway)
            board.AddNumber("Pollution", () => "Pollution it makes", "%", 0f, GameRules.Air.Dirtiest, () => build.Pollution + build.Dirt);
        else if (build.Definition.Pollution != 0f)
            board.AddNumber("Pollution", () => "Pollution it makes", "%", 0f, build.Definition.Pollution, () => build.Pollution);
        if (build.Fixture != null) AddFixture(board, build);
        if (build.Alarms != null) AddAlarms(board, build.Alarms);
        if (build.Damage != null) AddDamage(board, build.Damage);
        build.Task?.AddTo(board);
        return board;
    }

    private static void AddChoice(ControlBoard board, Build build) => board.AddSignal(new Signal
    {
        Key = Choice, GetName = () => "Choice", Kind = SignalKind.Resource, GetResource = () => build.Choice,
        ChangeResource = choice =>
        {
            if (build.World != null) build.World.SetChoice(build, choice);
            else build.Choice = choice;
        }
    });

    // 0 = automatic, 1 and up are the recipes in the order of the panel
    private static void AddRecipeChoice(ControlBoard board, Build build)
    {
        string[] names = RecipeTexts.GetNames(build.Definition);
        board.AddSignal(new Signal
        {
            Key = Recipe, GetName = () => "Recipe", Kind = SignalKind.Options, Options = names, Max = names.Length - 1,
            Get = () => RecipeTexts.GetNumber(build.Definition, build.ChosenRecipe),
            Change = number => build.ChooseRecipe(number < 0.5f ? null : build.Definition.Recipes[Mathf.RoundToInt(number) - 1])
        });
    }

    private static void AddStatus(ControlBoard board, Build build)
    {
        board.AddOnOff("Working", "Works", () => build.GetStatus(out _) == BuildStatus.Working);
        board.AddSignal(new Signal
        {
            Key = "Status", GetName = () => "Status", Kind = SignalKind.Options, Options = statusNames,
            Max = statusNames.Length - 1, Get = () => (int)build.GetStatus(out _)
        });
    }

    private static void AddRecipe(ControlBoard board, Build build)
    {
        if (build.Task is not { RunsRecipe: false })
            board.AddPercent("Progress", () => "Progress", () => build.ProductionProgress);

        int inputs = 0, outputs = 0;
        foreach (NodeDefinition node in build.Definition.Nodes)
        {
            if (node.Direction == NodeDirection.Input)
            {
                int slot = inputs++;
                AddPort(board, node, $"Input{inputs}", build.GetInput(slot), build.GetInputCapacity(slot), () =>
                    GetName(build.GetInput(slot), build.PortRecipe?.Inputs, slot, "Input"));
            }
            else if (node.Direction == NodeDirection.Output)
            {
                int slot = outputs++;
                AddPort(board, node, $"Output{outputs}", build.GetOutput(slot), build.GetOutputCapacity(slot), () =>
                    GetName(build.GetOutput(slot), build.PortRecipe?.Outputs, slot, "Output"));
            }
        }
    }

    // "Input 2, Coal"
    private static string GetName(NodeState content, ResourceAmount[] recipe, int slot, string side)
    {
        ResourceDefinition resource = content.Resource;
        if (resource == null && recipe != null && slot < recipe.Length) resource = recipe[slot].Resource;
        return resource != null ? $"{side} {slot + 1}, {resource.DisplayName}" : $"{side} {slot + 1}";
    }

    private static void AddPort(ControlBoard board, NodeDefinition node, string key, NodeState content, int capacity, Func<string> getName)
    {
        board.AddPercent(key, getName, () => capacity > 0 ? (float)content.Amount / capacity : 0f);
        if (node.Kind == ResourceKind.Fluid) AddTemperature(board, key + "_Temperature", () => getName() + ", temperature", () => content.Temperature);
    }

    public static void AddTemperature(ControlBoard board, string key, Func<string> getName, Func<float> get) =>
        board.AddNumber(key, getName, "°C", GameRules.Heat.Surroundings, 400f, get);

    private static void AddPower(ControlBoard board, Build build)
    {
        PowerDefinition power = build.Definition.Power;
        switch (power.Role)
        {
            case PowerRole.Consumer when build.NeedsPower:
                board.AddOnOff("HasPower", "Has power", () => build.HasPower);
                board.AddNumber("PowerDemand", () => "Power it needs", "kW", 0f, power.Kilowatts, () => build.WantsPower ? build.PowerDemand : 0f);
                board.AddPercent("Speed", () => "Power it gets", () => build.HasPower ? build.Speed : 0f);
                break;
            case PowerRole.Generator:
                board.AddNumber("PowerMade", () => "Makes", "kW", 0f, power.Kilowatts, () => build.PowerMade);
                board.AddNumber("PowerLost", () => "Not used", "kW", 0f, power.Kilowatts, () => build.PowerLost);
                break;
            case PowerRole.Battery:
                board.AddPercent("Charge", () => "Charge", () => build.Stored / power.Stores);
                AddNode(board, build.PowerNodes[0], "", "");
                break;
            case PowerRole.Pole:
                foreach (PowerNode node in build.PowerNodes)
                    AddNode(board, node, build.PowerNodes.Length == 1 ? "" : $"_{node.Index + 1}",
                        node.Color == NodeColor.None ? "" : $", {node.Color.ToString().ToLowerInvariant()}");
                break;
        }
    }

    private static void AddNode(ControlBoard board, PowerNode node, string ending, string color)
    {
        float most = node.Build.Definition.Power.Kilowatts;
        board.AddNumber("PowerIn" + ending, () => "Power in" + color, "kW", 0f, most, () => node.Arrives);
        board.AddNumber("PowerOut" + ending, () => "Power out" + color, "kW", 0f, most, () => node.Leaves);
    }

    private static void AddAlarms(ControlBoard board, Alarms alarms)
    {
        board.AddOnOff("AnyAlarm", "Any alarm", () => alarms.HasAny);
        board.AddOnOff("NewAlarm", "New alarm", () => alarms.IsLoud);
        board.AddButton("Silence", "Silence alarms", alarms.Silence);
        for (int i = 0; i < alarms.All.Count; i++)
        {
            Alarm alarm = alarms.All[i];
            board.AddOnOff("Alarm_" + alarm.Name.Replace(' ', '_'), $"Alarm {alarm.Number}, {alarm.Name.ToLowerInvariant()}", () => alarm.IsOn);
            board.AddText("#" + alarm.Name, () => alarm.Number);   // {#FUEL HOT} in a manual

            // Lamp_Alarm_01 and so on, for a model with a tile of its own for every alarm
            LampColor color = alarm.Level == AlertLevel.Danger ? LampColor.Red : LampColor.Amber;
            board.AddLamp($"Alarm_{i + 1:00}", () => alarm.IsOn ? new ControlBoard.Lamp(color, alarm.IsNew) : new ControlBoard.Lamp(LampColor.Off));
        }
    }

    private static void AddDamage(ControlBoard board, Damage damage)
    {
        board.AddPercent("Damage", () => "Damage", () => damage.Amount);
        board.AddOnOff("Broken", "Broken", () => damage.IsBroken);
        board.AddOnOff("Repair", "Repair it", () => damage.WantsRepair, isOn => damage.WantsRepair = isOn);
        board.Add("Repair", new ControlBoard.Control
        {
            OnlyByHand = true, Label = "Repair it", Get = () => damage.Repaired, Set = _ => { }, Hold = damage.Repair,
            GetText = () => $"{damage.Repaired:0%} done", GetLock = () => damage.RepairProblem
        });
    }

    private static void AddFixture(ControlBoard board, Build build)
    {
        Fixture fixture = build.Fixture;
        if (fixture is HeatGate gate)
        {
            float[] all = GameRules.Pipes.GateTemperatures;
            board.AddNumber(Limit, () => "Straight on from", "°C", Mathf.Min(all), Mathf.Max(all), () => gate.Limit, degrees => SetFixture(HeatGate.FindSetting(degrees)));
        }
        else if (fixture.CanSwitch) board.AddOnOff(Open, "Open", () => !fixture.IsClosed, isOpen => SetFixture(isOpen ? 0 : 1));

        // An open valve is a normal pipe, so nobody counts there
        if (fixture is not Valve)
            board.AddNumber("Flow", () => "Flow", "/s", 0f, build.Definition.Fixture.Pipe.Speed, () => fixture.Flow);

        // The line at its first port
        board.AddPercent("Line", () => "Line, how full", () => GetNetwork() is { Capacity: > 0 } line ? (float)line.Amount / line.Capacity : 0f);
        if (build.Definition.Fixture.Pipe.Kind == ResourceKind.Fluid)
            AddTemperature(board, "Line_Temperature", () => "Line, temperature", () =>
                GetNetwork() is { Contents: { Count: > 0 } contents } ? contents[0].Temperature : GameRules.Heat.Surroundings);

        PipeNetwork GetNetwork() => fixture.GetEnd(0).Network;

        void SetFixture(int setting)
        {
            if (build.World != null) build.World.SetFixture(build, setting);
            else fixture.Setting = setting;
        }
    }
}
