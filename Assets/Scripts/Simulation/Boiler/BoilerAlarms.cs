// What can be wrong with a boiler. Every line is a tile above the panel, and the numbers are the ones in its manual.
public static class BoilerAlarms
{
    public static Alarms Create(Boiler boiler, BoilerSafetySettings limits)
    {
        Alarms alarms = new(limits.AlarmTime, _ => { });
        bool Burns() => boiler.HasFlame;

        alarms.Add("DRUM LEVEL LOW", "Too little water in the drum", () => boiler.DrumLevel < -limits.WrongLevel, level: AlertLevel.Danger);
        alarms.Add("DRUM LEVEL HIGH", "Too much water in the drum", () => boiler.DrumLevel > limits.WrongLevel);
        alarms.Add("PRESSURE HIGH", "The pressure is too high", () => boiler.Pressure > limits.HighPressure.x, level: AlertLevel.Danger);
        alarms.Add("STEAM TEMP HIGH", "The steam is too hot", () => boiler.SteamTemperature > limits.HotSteam);
        alarms.Add("BLACK SMOKE", "Coal leaves the stack without burning", () => boiler.Smoke > limits.BlackSmoke);
        alarms.Add("FURNACE PRESSURE", "The fire blows out of the furnace", () => boiler.HasFans && boiler.Draught > 0f);
        alarms.Add("FLAME LOST", "The fire went out", () => boiler.HasLostFlame && !Burns(), level: AlertLevel.Danger);
        alarms.Add("BOILER TRIPPED", "The boiler stopped itself", () => boiler.IsStopped, level: AlertLevel.Danger);
        return alarms;
    }
}
