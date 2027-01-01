using static HUDTexts;

// The sentences of the inspect sign: what a machine is doing, why it stands still, and what it does with power.
public static class InspectTexts
{
    public const string WrongMode = "Only works in Sandbox mode. You can switch to that in the pause menu";

    private const float LeastPower = 0.5f;         // kW. Anything less would be shown as "0 kW".
    private const float FullSpeed = 0.985f;        // from here on a machine counts as running at full speed
    private const float FullBattery = 0.999f;      // part of what it can store
    private const float EmptyBattery = 1f;         // kJ

    public static string GetState(Build build, Weather weather, string interactKey)
    {
        if (build.Junction != null) return "Two pipes cross here without joining";
        if (build.IsWrongMode) return WrongMode;
        if (!build.IsOn) return "Switched off" + GetWho(build, BuildSignals.On);
        if (build.Fixture != null) return FixtureTexts.GetState(build, interactKey);
        if (TaskTexts.GetState(build) is string taskState) return taskState;

        PowerDefinition power = build.Definition.Power;
        bool onlyDoesPower = power.Role is not (PowerRole.None or PowerRole.Consumer) && build.ActiveRecipe == null;
        if (!onlyDoesPower) return GetMachineState(build);

        return power.Role switch
        {
            PowerRole.Generator => GetGeneratorState(power, weather, interactKey),
            PowerRole.Pole => GetPoleState(build),
            _ => GetBatteryState(build)
        };
    }

    // For a drain or an incinerator: from this many percent on it is a bad idea
    private const float BadDirt = 5f;
    public static bool IsDirty(Build build) => build.Dirt >= BadDirt;

    // " by hand", for whoever wonders why it does that
    public static string GetWho(Build build, string key) => build.WasSetBy(key) switch
    {
        SetBy.Hand => " by hand",
        SetBy.Logic => " by logic",
        _ => ""
    };

    public static string GetState(PipeNetwork network)
    {
        string length = network.Pipes.Count == 1 ? "1 pipe" : network.Pipes.Count + " joined pipes";
        return network.Contents.Count == 0 ? length + ", empty" : length;
    }

    public static bool HasProblem(Build build)
    {
        if (build.IsWrongMode) return true;
        if (build.Fixture != null) return FixtureTexts.HasProblem(build);
        if (TaskTexts.HasProblem(build)) return true;
        bool isStuck = build.GetStatus(out _) is
            BuildStatus.TooCold or BuildStatus.TooHot or BuildStatus.OutputFull or BuildStatus.NoPower;
        return isStuck || IsSlow(build) || HasPowerProblem(build);
    }

    private static bool HasPowerProblem(Build build) => build.Definition.Power.Role switch
    {
        PowerRole.Pole => (IsAnyFull(build) && !build.Definition.Power.HasWays) || !HasWireIn(build),
        PowerRole.Battery => !HasWireIn(build),
        _ => false
    };

    private static bool IsAnyFull(Build build)
    {
        foreach (PowerNode node in build.PowerNodes)
            if (node.IsFull) return true;
        return false;
    }

    private static bool HasWireIn(Build build)
    {
        foreach (PowerNode node in build.PowerNodes)
            if (node.HasWireIn) return true;
        return false;
    }

    private static bool HasWireOut(Build build)
    {
        foreach (PowerNode node in build.PowerNodes)
            if (node.HasWireOut) return true;
        return false;
    }

    private static bool IsSlow(Build build) =>
        build.NeedsPower && build.Speed < FullSpeed && build.GetStatus(out _) == BuildStatus.Working;

    private static string GetMachineState(Build build)
    {
        if (build.IsOn && build.Task?.StateText is string text) return text;

        BuildStatus status = build.GetStatus(out int slot);
        RecipeDefinition recipe = build.ActiveRecipe;
        return status switch
        {
            BuildStatus.NoRecipe => build.Definition.Recipes.Length == 0
                ? "Doesn't do anything yet"
                : "Starts with whatever it gets first",
            BuildStatus.MissingInput => $"Waiting for {recipe.Inputs[slot].Name}",
            BuildStatus.TooCold => $"{recipe.Inputs[slot].Resource.DisplayName} is too cold, " +
                $"needs {Degrees(recipe.Inputs[slot].NeedsAbove)}",
            BuildStatus.TooHot => $"{recipe.Inputs[slot].Resource.DisplayName} is too hot, " +
                $"waiting for {Degrees(recipe.Inputs[slot].NeedsBelow)}",
            BuildStatus.NoPower => GetNoPowerReason(build),
            BuildStatus.Off => "Switched off" + GetWho(build, BuildSignals.On),
            BuildStatus.OutputFull => build.GetOutput(slot).Resource is ResourceDefinition held && held != recipe.Outputs[slot].Resource
                ? $"{held.DisplayName} has to leave before it can go on"
                : $"No room for more {recipe.Outputs[slot].Name}",
            _ => GetWorkingState(build)
        };
    }

    public static string GetNoPowerReason(Build build)
    {
        if (build.Wires.Count == 0) return "Needs a wire to a power source";
        foreach (Wire wire in build.Wires)
            if (!wire.From.IsOn) return $"The {wire.From.Definition.Title} before it is off";
        return FindFullSource(build) is Build full ? DescribeFull(full) : "No power comes in";
    }

    private static string GetWorkingState(Build build)
    {
        if (!IsSlow(build))
            return build.NextRecipe == null ? "Working" : $"Finishes this job first, then {RecipeTexts.GetName(build.Definition, build.NextRecipe)}";
        string reason = FindFullSource(build) is Build full ? DescribeFull(full) : "Too little power";
        return $"Only {build.Speed:0%} speed. {reason}";
    }

    private static string DescribeFull(Build build) => $"The {build.Definition.Title} before it is full";

    // The pole or battery that a machine is wired to, if that carries all it can. Further back you can see it in the
    // x-ray view.
    private static Build FindFullSource(Build machine)
    {
        foreach (Wire wire in machine.Wires)
            if (wire.FromNode.IsFull) return wire.From;
        return null;
    }

    private static string GetGeneratorState(PowerDefinition power, Weather weather, string interactKey)
    {
        switch (power.Source)
        {
            case PowerSource.Sun:
                string sky = weather.Clock.IsNight ? "Night" : weather.Title;
                return $"{sky}, {weather.Sun:0%} sun";
            case PowerSource.Wind:
                return $"{weather.Title}, {weather.Wind:0%} wind";
            case PowerSource.Nothing:
                return "Gives as much power as the wires take";
            default:
                return CameraController.IsTopDown
                    ? "Turn it by hand in operate mode"
                    : $"Hold {interactKey} to turn it";
        }
    }

    private static string GetPoleState(Build pole)
    {
        if (pole.Wires.Count == 0) return "Not connected";
        if (!HasWireIn(pole)) return "All its wires take power away. R turns a wire";
        if (!HasWireOut(pole)) return "No wire takes power away. R turns a wire";
        if (IsAnyFull(pole)) return "Full. Add a second line or a stronger pole";
        return DescribeWires(pole.Definition.Power);
    }

    private static string GetBatteryState(Build battery)
    {
        if (battery.Wires.Count == 0) return "Not connected";
        if (!HasWireIn(battery)) return "Doesn't charge, all its wires take power away. R turns a wire";
        if (!HasWireOut(battery)) return "Only stores power, no wire takes it away";
        return battery.PowerNodes[0].IsFull ? "Gives all it can" : "Charges slower the fuller it is";
    }

    // "Red, 800 kW". The kW are what leaves it.
    public static string GetNodeFlow(PowerNode node)
    {
        string name = node.CanPassOn && node.Color == NodeColor.None ? "Carries" : GetName(node);
        return $"{char.ToUpperInvariant(name[0])}{name.Substring(1)} {Power(node.Leaves)}";
    }

    public static string GetNodeState(PowerNode node)
    {
        if (node.Wires.Count == 0) return "Not connected";
        if (node.CanTake && !node.HasWireIn) return "No wire in";
        if (node.CanGive && !node.HasWireOut) return "No wire out";
        string most = Power(node.Limit);
        return node.IsFull ? $"Full, {most} at most" : $"of {most}";
    }

    public static string GetConnection(Build machine)
    {
        if (machine.Wires.Count == 0) return "Not connected";
        return machine.HasPower ? "Uses power" : "No power";
    }

    public static string GetUse(Build machine)
    {
        float needed = machine.PowerDemand;
        return IsSlow(machine) ? $"{Power(needed * machine.Speed)} of {Power(needed)}" : Power(needed);
    }

    public static string GetGeneratorUse(Build generator)
    {
        if (generator.Wires.Count == 0) return "Not connected";
        if (generator.Definition.Power.Source == PowerSource.Nothing) return "There is no end to it";
        if (generator.PowerMade < LeastPower) return $"Can make {Power(generator.Definition.Power.Kilowatts)}";
        if (generator.PowerLost >= LeastPower) return $"{Power(generator.PowerLost)} is not used";
        return "All of it is used";
    }

    public static string GetBatteryUse(Build battery)
    {
        if (battery.Wires.Count == 0) return "Not connected";
        PowerNode node = battery.PowerNodes[0];
        float charging = node.Arrives - node.Leaves;
        if (charging >= LeastPower) return $"Charges with {Power(charging)}";
        if (charging <= -LeastPower) return $"Loses {Power(-charging)}";
        if (battery.Stored >= battery.Definition.Power.Stores * FullBattery) return "Full";
        return battery.Stored < EmptyBattery ? "Empty" : "Stays the same";
    }
}
