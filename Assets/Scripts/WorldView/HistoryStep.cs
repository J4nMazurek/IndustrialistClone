using System;
using System.Collections.Generic;

public enum HistoryThing { Build, Pipe, Wire, Choice, Setting, Cable }

// One step of undo: all changes of one frame, and how to tell the player about them.
public class HistoryStep
{
    private static readonly int ThingCount = Enum.GetValues(typeof(HistoryThing)).Length;
    private const int Closed = -1;   // not a frame, so nothing is added to this step anymore

    private readonly List<(Action undo, Action redo)> changes = new();
    private readonly int[] placed = new int[ThingCount];    // by HistoryThing
    private readonly int[] removed = new int[ThingCount];
    private int turnedWires;
    private int changedChoices;
    private int changedSettings;

    public int Frame { get; private set; }
    public long Cost { get; private set; }   // of everything together, less than 0 = the player got money

    public HistoryStep(int frame) => Frame = frame;

    public void Add(HistoryThing thing, int placedCount, int removedCount, long cost, Action undo, Action redo)
    {
        Cost += cost;
        changes.Add((undo, redo));
        placed[(int)thing] += placedCount;
        removed[(int)thing] += removedCount;
        if (thing == HistoryThing.Wire && placedCount == 0 && removedCount == 0) turnedWires++;
        if (thing == HistoryThing.Choice) changedChoices++;
        if (thing == HistoryThing.Setting) changedSettings++;
    }

    public void Undo()
    {
        Frame = Closed;
        for (int i = changes.Count - 1; i >= 0; i--) changes[i].undo();
    }

    public void Redo()
    {
        foreach ((_, Action redo) in changes) redo();
    }

    public string DescribeUndo()
    {
        string placedThings = Describe(placed);
        string removedThings = Describe(removed);
        if (placedThings != null && removedThings != null) return $"Moved {placedThings} back";
        if (placedThings != null) return $"Took away {placedThings}";
        if (removedThings != null) return $"Put back {removedThings}";
        if (turnedWires > 0) return $"Turned {Count(turnedWires, "wire")} back";
        if (changedChoices > 0) return "It has its old choice back";
        if (changedSettings > 0) return "It is set the way it was";
        return "The pipes are back the way they were";
    }

    public string DescribeRedo()
    {
        string placedThings = Describe(placed);
        string removedThings = Describe(removed);
        if (placedThings != null && removedThings != null) return $"Moved {placedThings} again";
        if (placedThings != null) return $"Placed {placedThings} again";
        if (removedThings != null) return $"Deleted {removedThings} again";
        if (turnedWires > 0) return $"Turned {Count(turnedWires, "wire")} around again";
        if (changedChoices > 0) return "It has the new choice again";
        if (changedSettings > 0) return "It is set the new way again";
        return "Changed the pipes again";
    }

    // Null if there is nothing. Wires come and go with their buildings, so they only count on their own.
    private static string Describe(int[] counts)
    {
        string builds = Count(counts[(int)HistoryThing.Build], "building");
        string pipes = Count(counts[(int)HistoryThing.Pipe], "pipe");
        if (builds != null && pipes != null) return $"{builds} and {pipes}";
        return builds ?? pipes ?? Count(counts[(int)HistoryThing.Wire], "wire") ??
            Count(counts[(int)HistoryThing.Cable], "data cable");
    }

    private static string Count(int number, string thing)
    {
        if (number == 0) return null;
        return number == 1 ? $"1 {thing}" : $"{number} {thing}s";
    }
}
