using static HUDTexts;

// The sentences about buildings that don't have a recipe but a task: storage, depots, the sorter and so on.
public static class TaskTexts
{
    // In one line for the build menu. Null if there is nothing to say.
    public static string Describe(BuildDefinition building) => building.Task switch
    {
        StorageTaskDefinition storage => $"Holds {Count(GetCapacity(building, NodeDirection.Output))} of one " +
            (storage.OnlyGas ? "gas" : building.Handles(ResourceKind.Fluid) ? "fluid" : "item"),
        WarehouseTaskDefinition => $"Holds {Count(GetCapacity(building, NodeDirection.Input))} items of any kind",
        DepotTaskDefinition depot => $"Sells {Count(depot.Carries)} " +
            (building.Handles(ResourceKind.Fluid) ? "of a fluid" : "items") + " per trip. It takes waste too, but that costs money",
        SorterTaskDefinition => "Sends one item straight on, and the rest to the sides",
        IncineratorTaskDefinition fire => $"Burns any item, {Number(fire.ItemsPerFire / fire.BurnTime)} per second. Waste and plastic make the air very dirty",
        FloodlightTaskDefinition => "Lights up the factory when it's dark",
        DispenserTaskDefinition => "Gives any item or fluid for free, as fast as the pipes can take it",
        TrashTaskDefinition => "Any item or fluid that comes in is gone, without pollution or costs",
        AlarmTaskDefinition alarm => $"Warns when a machine within {Number(alarm.Reach)} m loses its power",
        GateTaskDefinition gate => $"{gate.Type.Description}. {GetGateUse(gate.Type)}",
        _ => null
    };

    private static string GetGateUse(GateType type)
    {
        if (GateTypes.IsPressable(type)) return "Click it to use it. What it is set to is in logic mode";
        return type.Settings.Length > 0 || type.TextName != null ? "Click it to change its settings" : "Click it to see its signals";
    }

    private static int GetCapacity(BuildDefinition building, NodeDirection direction)
    {
        foreach (NodeDefinition node in building.Nodes)
            if (node.Direction == direction) return node.Capacity;
        return 0;
    }

    // What it is doing now. Null if its task has no texts here.
    public static string GetState(Build build)
    {
        if (build.Definition.Recipes.Length > 0) return null;
        if (build.GetStatus(out _) == BuildStatus.NoPower && build.Task is not AlarmTask { IsSounding: true })
            return InspectTexts.GetNoPowerReason(build);

        return build.Task switch
        {
            StorageTask storage => GetStorageState(storage),
            WarehouseTask warehouse => $"{Count(warehouse.Amount)} of {Count(warehouse.Capacity)} items" +
                (warehouse.Amount >= warehouse.Capacity ? ", full" : ""),
            DepotTask depot => GetDepotState(depot),
            SorterTask => build.Choice != null
                ? $"{build.Choice.DisplayName} goes straight on, the rest to the sides"
                : "Splits everything evenly over its outputs",
            IncineratorTask fire => build.GetStatus(out _) == BuildStatus.MissingInput
                ? "Waiting for something to burn"
                : InspectTexts.IsDirty(build) ? "Very dirty smoke! Better store this, or hand it in at a depot"
                : $"Burns {Number(fire.PerSecond)} items per second",
            FloodlightTask light => light.Mode != AutoMode.ByItself
                ? (light.Mode == AutoMode.On ? "Switched on" : "Switched off") + InspectTexts.GetWho(build, BuildSignals.Mode)
                : light.IsDark ? "On" : "Goes on when it gets dark",
            DispenserTask => build.Choice != null ? "Gives as much as the pipes can take" : "Gives nothing yet",
            TrashTask trash => trash.PerSecond > 0f ? $"{Rate(trash.PerSecond)} is gone" : "Waiting for something to throw away",
            AlarmTask alarm => GetAlarmState(build, alarm),
            MeterTask meter when build.Wires.Count > 0 => $"{Energy((float)meter.Total)} went through",
            PowerControlTask control => GetControlState(build, control),
            GateTask gate => GetGateState(gate.Gate),
            _ => null
        };
    }

    // Apart from having no power
    public static bool HasProblem(Build build) => build.Task switch
    {
        DepotTask depot => depot.Refused != null,
        IncineratorTask => InspectTexts.IsDirty(build),
        AlarmTask alarm => alarm.Cause != null || alarm.IsSounding,
        _ => build.IsOn && build.Task is { HasProblem: true }
    };

    private static string GetControlState(Build build, PowerControlTask control)
    {
        if (!build.PowerNodes[0].HasWireIn) return "No power comes in";
        return control.IsInOrder ? $"Output {control.First + 1} gets power first, then the others in order" : "Shares the power evenly over its outputs";
    }

    // "Out: 1", or for a lamp or display what goes in
    private static string GetGateState(Gate gate)
    {
        if (gate.Type.TextName != null && gate.Text.Length > 0) return gate.Text;
        bool hasOutput = gate.Out.Length > 0;
        return $"{(hasOutput ? gate.Type.Outputs : gate.Type.Inputs)[0]}: {Number(hasOutput ? gate.Out[0] : gate.In[0])}";
    }

    private static string GetStorageState(StorageTask storage)
    {
        if (storage.Content.Amount > 0) return storage.Level >= 1f ? "Full" : $"{storage.Level:0%} full";
        return storage.OnlyGas ? "Empty, takes any gas" : "Empty, holds one kind at a time";
    }

    private static string GetDepotState(DepotTask depot)
    {
        if (depot.Refused is ResourceDefinition refused)
            return refused.IsWaste ? $"You have no money to hand in {refused.DisplayName} ({WastePrice(refused)}), so it stays in the pipe"
                : $"Nobody takes {refused.DisplayName}, and it blocks the pipe";

        string vehicle = depot.Definition.Vehicle;
        if (depot.Phase != DepotPhase.Loading)
        {
            string onTheWay = depot.Phase == DepotPhase.Leaving ? $"The {vehicle} is leaving" : $"The {vehicle} is on its way back";
            return depot.Platform.Amount > 0 ? $"{onTheWay}, {Count(depot.Platform.Amount)} waiting" : onTheWay;
        }
        if (depot.Load.Amount == 0) return "Waiting for something to sell";
        long worth = depot.GetWorth(depot.Load);
        return $"The {vehicle} has {Count(depot.Load.Amount)} of {Count(depot.Definition.Carries)}, " +
            (worth < 0 ? $"and you pay {Money(-worth)} for that waste" : $"worth {Money(worth)}") + $". Leaves within {depot.TimeLeft:0} s";
    }

    private static string GetAlarmState(Build build, AlarmTask alarm)
    {
        if (alarm.Mode != AutoMode.ByItself)
            return (alarm.Mode == AutoMode.On ? "Switched on" : "Switched off") + InspectTexts.GetWho(build, BuildSignals.Mode);
        if (alarm.Cause == null) return $"All is well within {Number(alarm.Definition.Reach)} m";
        string cause = alarm.Cause.HasLostPower ? "has no power" : "is broken";
        string text = $"{alarm.Cause.Definition.Title} {cause}";
        return build.HasPower ? text : $"{text}. Sounds for {alarm.Reserve:0} s more on its own battery";
    }
}
