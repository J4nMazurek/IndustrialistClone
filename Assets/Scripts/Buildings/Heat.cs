using UnityEngine;

// The rules for temperature, in °C. Only fluids use it.
public static class Heat
{
    public const float Surroundings = 21f;   // what everything slowly drifts towards
    public const float HotFrom = 60f;        // from here on Water is called Hot Water

    // Seconds until a fluid that stands still in a machine has lost about two thirds of its heat
    private const float CoolingTime = 600f;

    // Heat one pipe cell loses per second. A full tier 1 cell (40) cools as fast as a machine does.
    private const float PipeLoss = 40f / CoolingTime;

    public static float CoolInMachine(float temperature, float seconds) =>
        Drift(temperature, seconds / CoolingTime);

    // Every cell loses the same heat, so a long line or a nearly empty one cools its contents faster
    public static float CoolInPipes(float temperature, float seconds, int cells, int amount) =>
        amount <= 0 ? temperature : Drift(temperature, seconds * PipeLoss * cells / amount);

    public static float Mix(float temperature, int amount, float otherTemperature, int otherAmount) =>
        amount + otherAmount <= 0
            ? temperature
            : (temperature * amount + otherTemperature * otherAmount) / (amount + otherAmount);

    // Heating never goes past the limit, and never cools what was already hotter
    public static float Raise(float temperature, float by, float limit) =>
        Mathf.Max(temperature, Mathf.Min(temperature + by, limit));

    private static float Drift(float temperature, float strength) =>
        Surroundings + (temperature - Surroundings) * Mathf.Exp(-strength);
}
