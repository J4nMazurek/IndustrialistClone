using UnityEngine;

// The rules for temperature, in °C. Only fluids use it. The numbers are in GameRules.
public static class Heat
{
    public static float CoolInMachine(float temperature, float seconds) =>
        Drift(temperature, seconds / GameRules.Heat.CoolingTime);

    // Every cell loses the same heat, so a long line or a nearly empty one cools its contents faster
    public static float CoolInPipes(float temperature, float seconds, int cells, int amount)
    {
        if (amount <= 0) return temperature;
        float lossPerCell = GameRules.Heat.PipeAmount / GameRules.Heat.CoolingTime;
        return Drift(temperature, seconds * lossPerCell * cells / amount);
    }

    // The temperature of two amounts of the same fluid together
    public static float Mix(float temperature, int amount, float otherTemperature, int otherAmount)
    {
        int total = amount + otherAmount;
        if (total <= 0) return temperature;
        return (temperature * amount + otherTemperature * otherAmount) / total;
    }

    // Heating never goes past the limit, and never cools what was already hotter
    public static float Raise(float temperature, float by, float limit) =>
        Mathf.Max(temperature, Mathf.Min(temperature + by, limit));

    // Moves a temperature towards that of the surroundings, quickly at first and then slower and slower
    private static float Drift(float temperature, float strength)
    {
        float surroundings = GameRules.Heat.Surroundings;
        return surroundings + (temperature - surroundings) * Mathf.Exp(-strength);
    }
}
