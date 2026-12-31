using UnityEngine;

// Counts how much passes per second, over the last few seconds (GameRules.Pipes.MeterTime)
public class FlowCounter
{
    private int[] steps = new int[1];
    private int latest;
    private int filled = 1;   // how many of the steps have been used
    private int sum;

    public float PerSecond => sum / (filled * GameRules.Steps.Seconds);

    public void Add(int amount)
    {
        steps[latest] += amount;
        sum += amount;
    }

    public void NextStep()
    {
        // Both numbers can be changed in the Inspector while playing
        int length = Mathf.Max(1, Mathf.RoundToInt(GameRules.Pipes.MeterTime * GameRules.Steps.PerSecond));
        if (steps.Length != length)
        {
            steps = new int[length];
            latest = filled = sum = 0;
        }
        else latest = (latest + 1) % length;

        sum -= steps[latest];
        steps[latest] = 0;
        filled = Mathf.Min(filled + 1, length);
    }
}
