using System;
using System.Collections.Generic;

public enum HistoryThing { Build, Pipe, Wire }

// What the player built and deleted, so it can be taken back. Everything that changes in the same frame is
// one step: a row, a box that was deleted, something that was moved. WorldController fills it.
public class History
{
    private class Step
    {
        public int Frame;
        public readonly List<(Action undo, Action redo)> Changes = new();
        public readonly int[] Placed = new int[3], Removed = new int[3];   // by HistoryThing
    }

    private const int MaxSteps = 100;

    private readonly List<Step> done = new(), undone = new();   // the last one is the next to go

    public bool CanUndo => done.Count > 0;
    public bool CanRedo => undone.Count > 0;

    public void Add(int frame, HistoryThing thing, int placed, int removed, Action undo, Action redo)
    {
        undone.Clear();
        if (done.Count == 0 || done[done.Count - 1].Frame != frame)
        {
            done.Add(new Step { Frame = frame });
            if (done.Count > MaxSteps) done.RemoveAt(0);
        }
        Step step = done[done.Count - 1];
        step.Changes.Add((undo, redo));
        step.Placed[(int)thing] += placed;
        step.Removed[(int)thing] += removed;
    }

    // Both return what happened, for the player. Null if there was nothing to do.
    public string Undo()
    {
        if (!CanUndo) return null;
        Step step = Take(done);
        for (int i = step.Changes.Count - 1; i >= 0; i--) step.Changes[i].undo();
        step.Frame = -1;   // nothing may be added to it anymore
        undone.Add(step);

        string placed = Describe(step.Placed), removed = Describe(step.Removed);
        return placed != null && removed != null ? $"Moved {placed} back"
            : placed != null ? $"Took away {placed}"
            : removed != null ? $"Put back {removed}"
            : "The pipes are back the way they were";
    }

    public string Redo()
    {
        if (!CanRedo) return null;
        Step step = Take(undone);
        foreach ((_, Action redo) in step.Changes) redo();
        done.Add(step);

        string placed = Describe(step.Placed), removed = Describe(step.Removed);
        return placed != null && removed != null ? $"Moved {placed} again"
            : placed != null ? $"Placed {placed} again"
            : removed != null ? $"Deleted {removed} again"
            : "Changed the pipes again";
    }

    private static Step Take(List<Step> steps)
    {
        Step step = steps[steps.Count - 1];
        steps.RemoveAt(steps.Count - 1);
        return step;
    }

    // Wires come and go with their buildings, so they only count on their own
    private static string Describe(int[] counts)
    {
        string builds = Count(counts[0], "building"), pipes = Count(counts[1], "pipe");
        if (builds != null && pipes != null) return $"{builds} and {pipes}";
        return builds ?? pipes ?? Count(counts[2], "wire");
    }

    private static string Count(int number, string thing) =>
        number == 0 ? null : number == 1 ? $"1 {thing}" : $"{number} {thing}s";
}
