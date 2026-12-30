using System;
using UnityEngine;

public enum WeatherKind { Sunny, Calm, Cloudy, Windy, Overcast, Storm }

// Decides how much solar panels and wind turbines make. It changes slowly from one kind to the next.
// Daylight and Rain show it. The numbers are in GameRules.
public class Weather
{
    private static readonly string[] KindNames = Enum.GetNames(typeof(WeatherKind));   // ToString makes garbage

    public WeatherKind Kind { get; private set; }
    public float ClearSky { get; private set; }   // 0 to 1, what the clouds let through
    public float Wind { get; private set; }       // 0 to 1
    public float Rain { get; private set; }       // 0 to 1, only to look at

    public DayClock Clock { get; } = new();

    // What solar panels make: less behind clouds and when the sun is low, nothing at night
    public float Sun => ClearSky * Clock.Strength;

    public string Title => Kind == WeatherKind.Sunny && Clock.IsNight ? "Clear" : KindNames[(int)Kind];

    private readonly System.Random random = new();
    private float timeLeft;   // seconds until the next kind
    private float mostRain;   // how hard it is going to rain, 0 to 1

    public Weather() => Set(WeatherKind.Sunny, true);

    // instantly = without the slow change
    public void Set(WeatherKind kind, bool instantly = false)
    {
        WeatherRules rules = GameRules.Weather;
        WeatherStrength goal = rules.Get(kind);

        Kind = kind;
        timeLeft = Mathf.Lerp(rules.LastsBetween.x, rules.LastsBetween.y, (float)random.NextDouble());
        bool staysDry = kind == WeatherKind.Overcast && random.NextDouble() < rules.DryOvercast;
        mostRain = staysDry ? 0f : goal.Rain;

        if (!instantly) return;
        ClearSky = goal.Sun;
        Wind = goal.Wind;
        Rain = mostRain;
    }

    public void Tick(float deltaTime)
    {
        Clock.Tick(deltaTime);
        timeLeft -= deltaTime;
        if (timeLeft <= 0f) Set(PickNext());

        WeatherRules rules = GameRules.Weather;
        WeatherStrength goal = rules.Get(Kind);
        ClearSky = Mathf.MoveTowards(ClearSky, goal.Sun, deltaTime / rules.ChangeTime);
        Wind = Mathf.MoveTowards(Wind, goal.Wind, deltaTime / rules.ChangeTime);

        // The clouds come first
        float cloudy = Mathf.InverseLerp(rules.RainStartsBelow, rules.FullRainBelow, ClearSky);
        Rain = Mathf.MoveTowards(Rain, mostRain * cloudy, deltaTime / rules.RainTime);
    }

    // Any kind in the list except the one it already is
    private WeatherKind PickNext()
    {
        WeatherStrength[] kinds = GameRules.Weather.Kinds;
        float total = 0f;
        foreach (WeatherStrength strength in kinds)
            if (strength.Kind != Kind) total += strength.HowOften;

        float place = (float)random.NextDouble() * total;
        foreach (WeatherStrength strength in kinds)
        {
            if (strength.Kind == Kind) continue;
            place -= strength.HowOften;
            if (place < 0f) return strength.Kind;
        }
        return Kind;
    }
}
