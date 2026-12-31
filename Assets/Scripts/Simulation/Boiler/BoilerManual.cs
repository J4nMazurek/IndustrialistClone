using static HUDTexts;

// The numbers in the operating book of a boiler. They come from its settings, so the book is always right.
public static class BoilerManual
{
    public static void AddTexts(ControlBoard board, Boiler boiler)
    {
        BoilerSettings settings = boiler.Settings;
        BoilerSafetySettings safety = settings.Safety;
        void Add(string name, float value) => board.AddText(name, () => Number(value));

        Add("PurgeTime", safety.PurgeTime);
        Add("BurnsAlone", settings.Fire.BurnsAlone);
        Add("LowPressure", settings.Steam.Leaves.x);
        Add("FullCoal", settings.Flow.FullCoal);
        Add("FullSteam", settings.Flow.FullSteam);
        Add("MostSteam", settings.Flow.FullSteam * (1f + settings.Fire.Bonus));
        Add("LowCO2", settings.Fire.GoodCO2.x);
        Add("HighCO2", settings.Fire.GoodCO2.y);
        Add("Bonus", settings.Fire.Bonus * 100f);
        Add("BonusStays", settings.Fire.BonusStays);
        Add("HighPressure", safety.HighPressure.x);
        Add("ValvePressure", safety.HighPressure.y);
        Add("HotSteam", safety.HotSteam);
        Add("BlackSmoke", safety.BlackSmoke);
        Add("TripLevel", safety.TripLevel);
        Add("WrongLevel", safety.WrongLevel);
        Add("RestartTime", safety.RestartTime);
        Add("WaitTime", settings.Hands.WaitTime);
    }
}
