using UnityEngine;
using static HUDTexts;

// The numbers in the manuals of the reactor. They come from its settings, so the manuals are always right.
public static class ReactorManual
{
    public static void AddTexts(ControlBoard board, ReactorTask task)
    {
        Reactor reactor = task.Reactor;
        ReactorSettings settings = reactor.Settings;
        ReactorWaterSettings water = settings.Water;
        ReactorSafetySettings safety = settings.Safety;
        ReactorPumpSettings pumps = settings.Pumps;
        void Add(string name, string text) => board.AddText(name, () => text);
        string Steps(float part) => reactor.Rods.ToSteps(part).ToString();
        string Metres(float level) => $"{Number(level * water.Metres)} m";
        static string Percent(float part) => $"{part * 100f:0}%";

        foreach (ReactorAlarms.Tile tile in reactor.Alarms.Tiles) Add("#" + tile.Name, tile.Number);

        Add("Megawatts", Number(settings.Core.Megawatts));
        Add("StartMinutes", Number(settings.StartMinutes));
        Add("StartEnergy", Energy(task.NeedsKilowatts * settings.StartMinutes * 60f));
        Add("NormalFuel", Number(water.Normal + settings.Core.FuelAboveWater));

        Add("Steps", Steps(1f));
        Add("HalfSteps", Steps(0.5f));
        Add("CriticalSteps", Steps(FindCritical(settings)));
        Add("MostUneven", Steps(settings.Rods.MostUneven));
        Add("DropTime", Number(settings.Rods.DropTime));

        Add("SafeSpeed", Percent(pumps.SafeSpeed));
        Add("OverheatTime", Number(pumps.OverheatTime / 60f));
        Add("CoolTime", Number(pumps.CoolTime));

        Add("Coolant", Number(water.CoolantPerSecond));
        Add("NormalWater", Number(water.Normal));
        Add("NormalFlow", Percent(water.NormalFlow));
        Add("NormalPressure", Number(water.NormalPressure));
        Add("NormalLevel", Metres(1f));
        Add("WarmStart", Number(water.WarmStart));
        Add("WarmTemperature", Number(reactor.Water.WarmFrom));
        Add("WarmPressure", Number(reactor.Water.WarmPressure));
        Add("ReliefOpensAt", Number(water.ReliefOpensAt));

        Add("Rods", settings.Fuel.Rods.ToString());
        Add("RodLasts", Number(settings.Fuel.RodLasts * settings.Fuel.Rods / 60f));
        Add("LeastRods", Mathf.CeilToInt(settings.Fuel.LeastToStart * settings.Fuel.Rods).ToString());
        Add("LowRods", Number(safety.LowFuel * settings.Fuel.Rods));

        Add("AlarmTime", Number(safety.AlarmTime));
        Add("HoldsRodsBelow", Number(safety.HoldsRodsBelow));
        Add("ShortPeriod", Number(safety.ShortPeriod));
        Add("ShortestPeriod", Number(safety.ShortestPeriod));
        Add("HighPower", Percent(safety.HighPower));
        Add("MostPower", Percent(safety.MostPower));
        Add("HotFuel", Number(safety.HotFuel));
        Add("HottestFuel", Number(safety.HottestFuel));
        Add("HotWater", Number(safety.HotWater));
        Add("HottestWater", Number(safety.HottestWater));
        Add("LowPressure", Number(safety.LowPressure));
        Add("LowestPressure", Number(safety.LowestPressure));
        Add("HighPressure", Number(safety.HighPressure));
        Add("HighestPressure", Number(safety.HighestPressure));
        Add("LowLevel", Metres(safety.LowLevel));
        Add("LowestLevel", Metres(safety.LowestLevel));
        Add("HighLevel", Metres(safety.HighLevel));
        Add("LeastFlow", Percent(safety.LeastFlow));

        Add("DamageFrom", Number(safety.DamageFrom));
        Add("BreaksAt", Percent(safety.BreaksAt));
        Add("RepairBelow", Number(safety.RepairBelow));
        Add("RepairTime", Number(safety.RepairTime));

        Add("AutoLeast", Percent(settings.Autopilot.LeastPower));
        Add("AutoPower", Percent(settings.Autopilot.MostPower));
    }

    // How far out the rods are when a warm reactor with fresh fuel starts to grow by itself
    private static float FindCritical(ReactorSettings settings)
    {
        ReactorCoreSettings core = settings.Core;
        float cold = GameRules.Heat.Surroundings, warm = settings.Water.WarmStart - cold, normal = settings.Water.Normal - cold;
        float missing = core.ShutdownMargin + core.HotWaterCosts * warm / normal + core.HotFuelCosts * warm / (normal + core.FuelAboveWater);
        float part = 0f;
        while (part < 1f && settings.Rods.Worth * ReactorRods.GetWorth(part) < missing) part += 0.005f;
        return part;
    }
}
