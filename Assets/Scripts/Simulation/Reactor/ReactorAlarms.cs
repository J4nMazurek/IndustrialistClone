using System;

// What can be wrong with a reactor. Every line is a tile on the wall of the control room, and the numbers are the ones
// in its manual. For some there is a higher limit at which the reactor stops by itself.
public static class ReactorAlarms
{
    public static Alarms Create(Reactor reactor, ReactorSafetySettings limits)
    {
        Alarms alarms = new(limits.AlarmTime, alarm => reactor.Note($"{alarm.Number} {alarm.Text}", alarm.Level));
        ReactorCore core = reactor.Core;
        ReactorWater water = reactor.Water;
        ReactorFuel fuel = reactor.Fuel;
        bool MakesPower() => core.Power > 0.05f;
        bool GrowsWithin(float seconds) => core.Power > 0.002f && core.Period > 0f && core.Period < seconds;

        alarms.Add("POWER HIGH", "Power is too high", () => core.Power > limits.HighPower, () => core.Power > limits.MostPower);
        alarms.Add("PERIOD SHORT", "Power grows too fast", () => GrowsWithin(limits.ShortPeriod), () => GrowsWithin(limits.ShortestPeriod));
        alarms.Add("FUEL HOT", "Fuel is too hot", () => core.HottestFuel > limits.HotFuel,
            () => core.HottestFuel > limits.HottestFuel, level: AlertLevel.Danger);
        alarms.Add("WATER HOT", "Water is too hot", () => water.Temperature > limits.HotWater, () => water.Temperature > limits.HottestWater);
        alarms.Add("PRESSURE HIGH", "Pressure is too high", () => water.Pressure > limits.HighPressure, () => water.Pressure > limits.HighestPressure);
        alarms.Add("PRESSURE LOW", "Pressure is too low", () => MakesPower() && water.Pressure < limits.LowPressure,
            () => MakesPower() && water.Pressure < limits.LowestPressure);
        alarms.Add("LEVEL LOW", "Too little water in the reactor", () => water.Level < limits.LowLevel,
            () => water.Level < limits.LowestLevel, level: AlertLevel.Danger);
        alarms.Add("LEVEL HIGH", "Too much water in the reactor", () => water.Level > limits.HighLevel);
        alarms.Add("FLOW LOW", "Pumps too slow for this power", () => core.Power > 0.25f && reactor.Flow < core.Power * 0.6f,
            () => core.Power > 0.25f && reactor.Flow < limits.LeastFlow);
        alarms.Add("PUMP FAULT", "A pump has trouble", () => Array.Exists(reactor.Pumps, pump => !pump.IsHealthy || pump.Heat > 0.6f));
        alarms.Add("NO COOLANT", "No fresh coolant takes the heat away", () => reactor.IsHeatStuck);
        alarms.Add("RODS UNEVEN", "Rod banks are too far apart", () => MakesPower() && reactor.Rods.HotSpot > 1f);
        alarms.Add("XENON HIGH", "Xenon slows the reactor down", () => core.Xenon > limits.HighXenon);
        alarms.Add("FUEL LOW", "Fuel is running out", () => core.Power > 0.02f && fuel.Filled < limits.LowFuel);
        alarms.Add("NO POWER", "The building has no power", () => !reactor.HasPower, () => !reactor.HasPower, level: AlertLevel.Danger);
        alarms.Add("CORE DAMAGE", "The core is damaged", () => reactor.Damage.Amount > 0.005f, level: AlertLevel.Danger);
        return alarms;
    }
}
