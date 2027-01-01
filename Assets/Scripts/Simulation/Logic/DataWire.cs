using System;
using UnityEngine;

// One signal of a building, as the end of a data cable
public readonly struct DataEnd : IEquatable<DataEnd>
{
    public readonly Build Build;
    public readonly string Key;

    public DataEnd(Build build, string key)
    {
        Build = build;
        Key = key;
    }

    public bool TryGetSignal(out Signal signal)
    {
        signal = null;
        return Build != null && Build.Board.TryGetSignal(Key, out signal);
    }

    public bool Equals(DataEnd other) => Build == other.Build && Key == other.Key;
}

// A data cable: carries what one signal says to another one. It has nothing to do with electricity.
public class DataWire
{
    public int InstanceID { get; }
    public DataEnd From { get; private set; }   // something that can be read
    public DataEnd To { get; private set; }     // something that can be set

    public Signal Source { get; private set; }
    public Signal Target { get; private set; }

    public float Value => Source.Value;

    public DataWire(int instanceID, DataEnd from, DataEnd to)
    {
        InstanceID = instanceID;
        From = from;
        To = to;
        FindSignals();
    }

    // For a building that is replaced by another version of itself, like a valve in a better pipe
    public void Replace(Build old, Build version)
    {
        if (From.Build == old) From = new DataEnd(version, From.Key);
        if (To.Build == old) To = new DataEnd(version, To.Key);
        FindSignals();
    }

    private void FindSignals()
    {
        From.TryGetSignal(out Signal source);
        To.TryGetSignal(out Signal target);
        (Source, Target) = (source, target);
    }

    // Metres along the grid from the side of one building to the side of the other, so a big machine isn't further away
    public static float GetLength(Build from, Build to)
    {
        return 1f + GetGap(from.Position.x, from.Size.x, to.Position.x, to.Size.x) + GetGap(from.Position.y, from.Size.y, to.Position.y, to.Size.y);

        static int GetGap(int a, int sizeA, int b, int sizeB) => Mathf.Max(0, b - (a + sizeA), a - (b + sizeB));
    }

    // The longer one of the two, the same as with power lines
    public static float GetReach(Build from, Build to) => Mathf.Max(GetReach(from), GetReach(to));

    public static float GetReach(Build build) => build.Definition.DataReach > 0f ? build.Definition.DataReach : GameRules.Logic.Reach;

    public static bool IsTooFar(Build from, Build to) => GetLength(from, to) > GetReach(from, to);
}
