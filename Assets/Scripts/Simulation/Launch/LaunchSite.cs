using System;
using UnityEngine;

// What the desks look at: the tanks, the wind, the ships and the arms. By hand something isn't right now and then.
public class LaunchSite
{
    private readonly LaunchSettings settings;
    private readonly System.Random random;
    private float time;
    private float tooHighFor;      // seconds the pressure stays too high
    private bool isHydrogenHigh;   // or the oxygen
    private bool wasArmLocked;

    public float Filled { get; private set; }        // 0 to 1, both tanks
    public float Hydrogen { get; private set; }      // bar
    public float Oxygen { get; private set; }        // bar
    public float Wind { get; private set; }          // m/s
    public float ShipLeavesIn { get; private set; }  // seconds, 0 = no ship

    public bool IsPressureGood => IsIn(Hydrogen, settings.Tanks.Hydrogen) && IsIn(Oxygen, settings.Tanks.Oxygen);
    public bool IsTooWindy => Wind > settings.Wind.Most;

    public LaunchSite(LaunchSettings settings, System.Random random)
    {
        this.settings = settings;
        this.random = random;
    }

    // weatherWind goes from 0 to 1
    public void Tick(float deltaTime, float filled, float weatherWind)
    {
        time += deltaTime;
        Filled = filled;
        ShipLeavesIn = Mathf.Max(0f, ShipLeavesIn - deltaTime);
        tooHighFor = Mathf.Max(0f, tooHighFor - deltaTime);
        Hydrogen = GetPressure(settings.Tanks.Hydrogen, isHydrogenHigh, 0.9f);
        Oxygen = GetPressure(settings.Tanks.Oxygen, !isHydrogenHigh, 0.7f);

        LaunchWindSettings wind = settings.Wind;
        float gust = Mathf.Sin(time * Mathf.PI * 2f / wind.GustTime) * 0.7f + Mathf.Sin(time * 1.9f) * 0.3f;
        Wind = Mathf.Max(0f, weatherWind * (wind.InStorm + gust * wind.Gusts));
    }

    // It boils all the time, so it is never quite the same
    private float GetPressure(Vector2 normal, bool isHighOne, float speed)
    {
        float middle = (normal.x + normal.y) * 0.5f, room = (normal.y - normal.x) * 0.5f;
        float high = isHighOne ? Mathf.Clamp01(tooHighFor) * room * 1.6f : 0f;
        return Mathf.Lerp(0f, middle, Filled * 1.5f) + (Mathf.Sin(time * speed) * 0.3f * room + high) * Filled;
    }

    // When somebody at the desk is going to launch it
    public void MakeTrouble()
    {
        wasArmLocked = false;
        if (random.NextDouble() >= settings.Tanks.TooHigh) return;
        tooHighFor = settings.Tanks.TooHighFor;
        isHydrogenHigh = random.Next(2) == 0;
    }

    public string FindFuelProblem() => FindTankProblem(Hydrogen, settings.Tanks.Hydrogen);
    public string FindOxygenProblem() => FindTankProblem(Oxygen, settings.Tanks.Oxygen);

    private string FindTankProblem(float pressure, Vector2 normal)
    {
        if (Filled < 1f) return "TANKS NOT FULL";
        return IsIn(pressure, normal) ? null : "PRESSURE";
    }

    public string FindWeatherProblem() => IsTooWindy ? "WIND" : null;

    public string FindRangeProblem()
    {
        if (ShipLeavesIn <= 0f && random.NextDouble() < settings.Desks.ShipInTheWay) ShipLeavesIn = settings.Desks.ShipLeavesIn;
        return ShipLeavesIn > 0f ? "SHIP" : null;
    }

    public string FindArmProblem()
    {
        if (Filled < 1f) return "STILL FILLING";
        if (wasArmLocked || random.NextDouble() >= settings.Desks.ArmLocked) return null;
        wasArmLocked = true;
        return "ARM LOCKED";
    }

    private static bool IsIn(float value, Vector2 range) => value >= range.x && value <= range.y;
}
