using UnityEngine;
using static HUDTexts;

// The numbers in the launch procedure. They come from the settings, so it is always right.
public static class LaunchManual
{
    public static void AddTexts(ControlBoard board, LaunchTask task)
    {
        LaunchSettings settings = task.Count.Settings;
        LaunchCountSettings count = settings.Count;
        void Add(string name, string text) => board.AddText(name, () => text);
        void AddTime(string name, float clock) => Add(name, $"T-{(int)clock / 60}:{(int)clock % 60:00}");

        AddTime("CountFrom", count.From);
        AddTime("AskDesks", count.Desks);
        AddTime("TurnKey", count.Key);
        AddTime("PressButton", count.Button);
        AddTime("Water", count.Water);
        AddTime("Arms", count.Arms);
        AddTime("Engines", count.Engines);
        AddTime("Thrust", count.Thrust);
        Add("Hydrogen", GetRange(settings.Tanks.Hydrogen));
        Add("Oxygen", GetRange(settings.Tanks.Oxygen));
        Add("PressureTime", Number(settings.Tanks.TooHighFor));
        Add("MostWind", Number(settings.Wind.Most));
        Add("ShipTime", Number(settings.Desks.ShipLeavesIn));
        Add("Extra", Number(settings.Pay.ExtraByHand * 100f));
        Add("WaitTime", Number(settings.Hands.WaitTime));
        Add("StageAway", $"T+0:{settings.Flight.StageAway:00}");
        Add("Orbit", $"T+0:{settings.Flight.Orbit:00}");
        board.AddText("Launches", () => task.Count.Launches.ToString());
    }

    private static string GetRange(Vector2 pressure) => System.FormattableString.Invariant($"{pressure.x:0.0} to {pressure.y:0.0} bar");
}
