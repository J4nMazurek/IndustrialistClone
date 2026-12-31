using static HUDTexts;

// The sentences of the inspect sign: what a machine is doing, why it stands still, and what it does with power.
public static class InspectTexts
{
    private const float LeastPower = 0.5f;         // kW. Anything less would be shown as "0 kW".
    private const float FullSpeed = 0.985f;        // from here on a machine counts as running at full speed
    private const float FullBattery = 0.999f;      // part of what it can store
    private const float EmptyBattery = 1f;         // kJ

    public static string GetState(Build build, Weather weather, string interactKey)
    {
        if (build.Junction != null) return "Two pipes cross here without joining";
        if (!build.IsOn) return "Switched off";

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

    public static string GetState(PipeNetwork network)
    {
        string length = network.Pipes.Count == 1 ? "1 pipe" : network.Pipes.Count + " joined pipes";
        return network.Contents.Count == 0 ? length + ", empty" : length;
    }

    public static bool HasProblem(Build build)
    {
        bool isStuck = build.GetStatus(out _) is
            BuildStatus.TooCold or BuildStatus.TooHot or BuildStatus.OutputFull or BuildStatus.NoPower;
        bool isBadPole = build.Definition.Power.Role == PowerRole.Pole && (build.IsFull || !build.HasSource);
        return isStuck || isBadPole || IsSlow(build) || (build.IsOn && build.Task is { HasProblem: true });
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
            BuildStatus.Off => "Switched off",
            BuildStatus.OutputFull => $"No room for more {recipe.Outputs[slot].Name}",
            _ => GetWorkingState(build)
        };
    }

    private static string GetNoPowerReason(Build build)
    {
        if (build.Wires.Count == 0) return "Needs a wire to a power source";
        if (!build.HasSource) return "Its wires don't come from a power source";
        if (build.BlockedBy != null) return $"Not enough power gets through the {build.BlockedBy.Definition.Title}";
        return "There is no power left for it";
    }

    private static string GetWorkingState(Build build)
    {
        if (!IsSlow(build)) return "Working";
        string reason = build.BlockedBy != null
            ? $"no more power gets through the {build.BlockedBy.Definition.Title}"
            : "there is too little power";
        return $"Only {build.Speed:0%} speed, {reason}";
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
            default:
                return CameraController.IsTopDown
                    ? "Turn it by hand in operate mode"
                    : $"Hold {interactKey} to turn it";
        }
    }

    private static string GetPoleState(Build pole)
    {
        if (pole.Wires.Count == 0) return "Not connected";
        if (!pole.HasWireIn) return "No wire brings power here";
        if (!pole.HasSource) return "Its wires don't come from a power source";
        if (!pole.HasWireOut) return "No wire takes power away from here";
        if (pole.IsFull) return "Full. Add a second line or a stronger pole";
        return DescribeWires(pole.Definition.Power);
    }

    private static string GetBatteryState(Build battery)
    {
        if (battery.Wires.Count == 0) return "Not connected";
        if (!battery.HasWireIn) return "Doesn't charge, no wire brings power here";
        if (!battery.HasWireOut) return "Only stores power, no wire takes it away";
        return DescribeWires(battery.Definition.Power);
    }

    public static string GetConnection(Build machine)
    {
        if (machine.Wires.Count == 0) return "Not connected";
        return machine.HasSource ? "Uses power" : "No power source";
    }

    public static string GetUse(Build machine)
    {
        float needed = machine.Definition.Power.Kilowatts;
        return IsSlow(machine) ? $"{Power(needed * machine.Speed)} of {Power(needed)}" : Power(needed);
    }

    public static string GetGeneratorUse(Build generator)
    {
        if (generator.Wires.Count == 0) return "Not connected";
        if (generator.PowerMade < LeastPower) return $"Can make {Power(generator.Definition.Power.Kilowatts)}";
        if (generator.PowerLost >= LeastPower) return $"{Power(generator.PowerLost)} is not used";
        return "All of it is used";
    }

    public static string GetBatteryUse(Build battery)
    {
        if (battery.Wires.Count == 0) return "Not connected";
        if (battery.PowerFlow >= LeastPower) return $"Charges with {Power(battery.PowerFlow)}";
        if (battery.PowerFlow <= -LeastPower) return $"Gives {Power(-battery.PowerFlow)}";
        if (battery.Stored >= battery.Definition.Power.Stores * FullBattery) return "Full";
        return battery.Stored < EmptyBattery ? "Empty" : "Not in use";
    }

    public static bool PassesPowerOn(Build build) => build.IsFull || build.PowerPassed >= LeastPower;
}
