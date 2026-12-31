using UnityEngine;

// How dirty the air is, for the whole map. Every machine adds a number of percent for as long as it works, and purifiers
// and trees take some away. The air goes towards the sum of them slowly, so it also clears up by itself.
// Below 0 it is cleaner than nature. What things sell for goes along with it.
public class Air
{
    public float Pollution { get; private set; }   // %
    public float Target { get; private set; }      // where it goes when nothing changes

    // What everything sells for, compared to its price
    public float PriceFactor => Mathf.Max(0f, 1f - Pollution / 100f * GameRules.Air.PriceDrop);

    private const float SettleTime = 3f;   // seconds, so Target doesn't jump when a machine waits for a moment

    private float sum;   // of the machines that worked in this step

    // In every step, for a machine that works. Less than 0 cleans.
    public void Add(float percent) => sum += percent;

    // All at once, for what is burnt or thrown away
    public void Dump(ResourceDefinition resource, int amount) => Pollution += resource.Pollution * amount / 1000f;

    public void Tick(float deltaTime)
    {
        // Every next percent below 0 is harder to get
        float cleanest = GameRules.Air.Cleanest;
        float target = sum >= 0f ? sum : cleanest * (1f - Mathf.Exp(-sum / cleanest));
        sum = 0f;
        Target = Mathf.Lerp(target, Target, Mathf.Exp(-deltaTime / SettleTime));
        Pollution = Mathf.Lerp(target, Pollution, Mathf.Exp(-deltaTime / (GameRules.Air.Minutes * 60f)));
        Pollution = Mathf.Clamp(Pollution, cleanest, GameRules.Air.Dirtiest);
    }
}
