using System;
using UnityEngine;

// Which hole goes first. The numbers of the holes are those on the model: the back row from left to right, then the front row.
public enum BlastPattern { Row, V, Centre }

public static class BlastPatterns
{
    public const int Columns = 8, Holes = Columns * 2;

    public static string GetName(BlastPattern pattern) => pattern switch
    {
        BlastPattern.Row => "Row",
        BlastPattern.V => "V",
        _ => "Centre"
    };

    // For every hole when it goes off, from 0 for the first to 1 for the last
    public static float[] GetDelays(BlastPattern pattern)
    {
        float[] delays = new float[Holes];
        for (int hole = 0; hole < Holes; hole++) delays[hole] = GetOrder(pattern, hole);
        float last = Mathf.Max(delays), first = Mathf.Min(delays);
        return Array.ConvertAll(delays, delay => (delay - first) / (last - first));
    }

    private static float GetOrder(BlastPattern pattern, int hole)
    {
        int column = hole % Columns;
        bool isFront = hole >= Columns;
        float side = Mathf.Abs(column - (Columns - 1) * 0.5f);
        float after = column >= Columns / 2 ? 0.3f : 0f;   // the right one of two just after the left one, or you couldn't count them
        return pattern switch
        {
            BlastPattern.Row => hole,
            BlastPattern.V => side + after + (isFront ? 0f : 2f),
            _ => side * side * 0.5f + after + (isFront ? 0.6f : 0f)
        };
    }
}
