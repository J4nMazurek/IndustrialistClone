// The gauges of the reactor as signals, for logic. What can be set are the controls of its desks, in ReactorBoard.
public static class ReactorSignals
{
    public static void AddTo(ControlBoard board, ReactorTask task)
    {
        Reactor reactor = task.Reactor;
        ReactorCore core = reactor.Core;
        ReactorWater water = reactor.Water;
        ReactorSettings settings = reactor.Settings;
        float cold = GameRules.Heat.Surroundings;

        board.AddPercent("CorePower", () => "Power", () => core.Power);
        board.AddNumber("Heat", () => "Heat", "MW", 0f, settings.Core.Megawatts, () => reactor.HeatMegawatts);
        board.AddNumber("Period", () => "Period", "s", -300f, 300f, () => core.Period);
        board.AddNumber("Reactivity", () => "Reactivity", "$", -8f, 1f, () => core.Reactivity);
        board.AddNumber("FuelTemperature", () => "Fuel temperature", "°C", cold, settings.Safety.HotFuel, () => core.HottestFuel);
        board.AddNumber("Xenon", () => "Xenon", "%", 0f, 100f, () => core.Xenon * 100f);
        board.AddNumber("RodsOut", () => "Rods, where they are", "steps", 0f, settings.Rods.Steps, () => reactor.Rods.Average * settings.Rods.Steps);

        board.AddNumber("WaterTemperature", () => "Water temperature", "°C", cold, settings.Safety.HotWater, () => water.Temperature);
        board.AddNumber("Pressure", () => "Pressure", "MPa", 0f, settings.Safety.HighPressure, () => water.Pressure);
        board.AddNumber("WaterLevel", () => "Water level", "m", 0f, settings.Water.Metres, () => water.LevelInMetres);
        board.AddNumber("BoronLevel", () => "Boron", "ppm", 0f, settings.Water.MostBoron, () => water.Boron);
        board.AddPercent("CoreFlow", () => "Flow of the pumps", () => reactor.Flow);
        board.AddNumber("CoolantFlow", () => "Coolant that takes heat away", "/s", 0f, settings.Water.CoolantPerSecond, () => task.CoolantFlow);

        board.AddNumber("FuelRods", () => "Fuel rods in the core", "", 0f, settings.Fuel.Rods, () => reactor.Fuel.Rods);
        board.AddOnOff("IsStopped", "Stopped by a scram", () => reactor.IsStopped);
    }
}
