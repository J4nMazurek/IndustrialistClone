using UnityEngine;

public enum WeatherKind { Sunny, Calm, Cloudy, Windy, Overcast, Storm }

// Decides how much solar panels and wind turbines make. It changes slowly from one kind to the next.
// Daylight and Rain show it.
public class Weather
{
    private const float ChangeTime = 30f;   // seconds to go all the way from no sun or wind to full
    private const float MinTime = 60f, MaxTime = 180f;   // how long one kind lasts
    private const float RainTime = 15f;     // seconds from dry to the heaviest rain
    private const float DryOvercast = 0.5f; // how often it stays dry while it is overcast

    // How much of their power solar panels and wind turbines make, and how much it rains, by WeatherKind
    private static readonly (float sun, float wind, float rain)[] Strengths =
    {
        (1f, 0.6f, 0f), (0.95f, 0.2f, 0f), (0.55f, 0.5f, 0f), (0.8f, 0.95f, 0f), (0.25f, 0.4f, 0.3f), (0.1f, 1f, 1f)
    };

    public WeatherKind Kind { get; private set; }
    public float Clear { get; private set; }  // 0 to 1, what the clouds let through
    public float Wind { get; private set; }   // 0 to 1
    public float Rain { get; private set; }   // 0 to 1, only to look at

    public DayClock Clock { get; } = new();

    // What solar panels make: less behind clouds and when the sun is low, nothing at night
    public float Sun => Clear * Clock.Strength;

    public string Title => Kind == WeatherKind.Sunny && Clock.IsNight ? "Clear" : Kind.ToString();

    private readonly System.Random random = new();   // Unity's own can't be used while a World is being loaded
    private float timeLeft;
    private float mostRain;

    public Weather() => Set(WeatherKind.Sunny, true);

    // instantly = without the slow change
    public void Set(WeatherKind kind, bool instantly = false)
    {
        Kind = kind;
        timeLeft = Mathf.Lerp(MinTime, MaxTime, (float)random.NextDouble());
        mostRain = kind == WeatherKind.Overcast && random.NextDouble() < DryOvercast ? 0f : Strengths[(int)kind].rain;
        if (instantly) (Clear, Wind, Rain) = (Strengths[(int)kind].sun, Strengths[(int)kind].wind, mostRain);
    }

    public void Tick(float deltaTime)
    {
        Clock.Tick(deltaTime);
        timeLeft -= deltaTime;
        if (timeLeft <= 0f)   // any kind except the one it already is
            Set((WeatherKind)(((int)Kind + random.Next(1, Strengths.Length)) % Strengths.Length));

        (float sun, float wind, _) = Strengths[(int)Kind];
        Clear = Mathf.MoveTowards(Clear, sun, deltaTime / ChangeTime);
        Wind = Mathf.MoveTowards(Wind, wind, deltaTime / ChangeTime);
        // The clouds come first
        Rain = Mathf.MoveTowards(Rain, mostRain * Mathf.InverseLerp(0.6f, 0.3f, Clear), deltaTime / RainTime);
    }
}
