using UnityEngine;

public enum WeatherKind { Sunny, Calm, Cloudy, Windy, Overcast, Storm }

// Decides how much solar panels and wind turbines make. It changes slowly from one kind to the next.
public class Weather
{
    private const float ChangeTime = 30f;   // seconds to go all the way from no sun or wind to full
    private const float MinTime = 60f, MaxTime = 180f;   // how long one kind lasts

    // How much of their power solar panels and wind turbines make, by WeatherKind
    private static readonly (float sun, float wind)[] Strengths =
    {
        (1f, 0.6f), (0.95f, 0.2f), (0.55f, 0.5f), (0.8f, 0.95f), (0.25f, 0.4f), (0.1f, 1f)
    };

    public WeatherKind Kind { get; private set; }
    public float Sun { get; private set; }    // 0 to 1
    public float Wind { get; private set; }   // 0 to 1

    private readonly System.Random random = new();   // Unity's own can't be used while a World is being loaded
    private float timeLeft;

    public Weather() => Set(WeatherKind.Sunny, true);

    // instantly = without the slow change
    public void Set(WeatherKind kind, bool instantly = false)
    {
        Kind = kind;
        timeLeft = Mathf.Lerp(MinTime, MaxTime, (float)random.NextDouble());
        if (instantly) (Sun, Wind) = Strengths[(int)kind];
    }

    public void Tick(float deltaTime)
    {
        timeLeft -= deltaTime;
        if (timeLeft <= 0f)   // any kind except the one it already is
            Set((WeatherKind)(((int)Kind + random.Next(1, Strengths.Length)) % Strengths.Length));

        (float sun, float wind) = Strengths[(int)Kind];
        Sun = Mathf.MoveTowards(Sun, sun, deltaTime / ChangeTime);
        Wind = Mathf.MoveTowards(Wind, wind, deltaTime / ChangeTime);
    }
}
