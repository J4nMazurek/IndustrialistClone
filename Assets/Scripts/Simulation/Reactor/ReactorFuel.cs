using System.Collections.Generic;
using UnityEngine;

// The fuel rods in the core. They are used up one after the other, and every used one makes room for a new one.
public class ReactorFuel
{
    private const float FeltTime = 15f;   // seconds

    private readonly ReactorFuelSettings settings;
    private readonly Queue<float> lasts = new();   // of every rod, see ReactorFuelKind. The oldest one is used up first.
    private float loading;   // seconds until the next one can go in
    private float sinceLoad = float.PositiveInfinity;   // seconds
    private float felt;      // rods, follows slowly so a new one doesn't give the power a kick

    public float Rods { get; private set; }        // what is left, counted in fresh rods
    public int SpentRods { get; private set; }     // used up and still in the core
    public int Capacity => settings.Rods;
    public float Filled => Rods / settings.Rods;   // 0 to 1
    public bool CanStart => Filled >= settings.LeastToStart;
    public bool HasSpent => SpentRods > 0;

    // Spent rods take up room until somebody takes them away
    public bool HasRoom => Mathf.CeilToInt(Rods - 0.001f) + SpentRods < settings.Rods;
    public bool CanLoad(float pause) => loading <= 0f && HasRoom && sinceLoad >= pause;   // pause = seconds between two rods

    public ReactorFuel(ReactorFuelSettings settings) => this.settings = settings;

    // $ that the used up part misses. A core that is nearly full hardly notices.
    public float Reactivity => -settings.EmptyCosts * Missing * Missing;
    private float Missing => 1f - felt / settings.Rods;

    public void Tick(float deltaTime, float power)
    {
        loading = Mathf.Max(0f, loading - deltaTime);
        sinceLoad += deltaTime;
        felt = Mathf.Lerp(felt, Rods, deltaTime / FeltTime);
        Use(power * deltaTime / LastsNow);
    }

    // Seconds the rod that is being used up lasts at full power
    public float LastsNow => settings.RodLasts * (lasts.Count > 0 ? lasts.Peek() : 1f);

    private void Use(float rods)
    {
        int before = Mathf.CeilToInt(Rods - 0.001f);
        Rods = Mathf.Max(0f, Rods - rods);
        int used = before - Mathf.CeilToInt(Rods - 0.001f);
        SpentRods += used;
        for (int i = 0; i < used && lasts.Count > 0; i++) lasts.Dequeue();
    }

    public void Load(float rodLasts = 1f)
    {
        Rods += 1f;
        lasts.Enqueue(rodLasts);
        loading = settings.LoadTime;
        sinceLoad = 0f;
    }

    public void TakeSpent(int count) => SpentRods -= count;

    // What a repair throws away
    public void Lose(float part) => Use(Rods * part);
}
