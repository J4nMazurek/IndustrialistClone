using System;
using System.Collections.Generic;

// What the player built and deleted, so it can be taken back. WorldController fills it.
// Everything that changes in the same frame is one step: a row, a box that was deleted, something that was moved.
public class History
{
    private readonly int mostSteps;
    private readonly List<HistoryStep> done = new();     // the last one is the next to undo
    private readonly List<HistoryStep> undone = new();   // the last one is the next to redo

    public bool CanUndo => done.Count > 0;
    public bool CanRedo => undone.Count > 0;

    public History(int mostSteps) => this.mostSteps = mostSteps;

    // placed and removed are how many things the player sees come and go
    public void Add(int frame, HistoryThing thing, int placed, int removed, Action undo, Action redo)
    {
        undone.Clear();
        bool isNewStep = done.Count == 0 || done[done.Count - 1].Frame != frame;
        if (isNewStep)
        {
            done.Add(new HistoryStep(frame));
            if (done.Count > mostSteps) done.RemoveAt(0);
        }
        done[done.Count - 1].Add(thing, placed, removed, undo, redo);
    }

    // Both return what happened, for the player. Null if there was nothing to do.
    public string Undo()
    {
        if (!CanUndo) return null;
        HistoryStep step = TakeLast(done);
        step.Undo();
        undone.Add(step);
        return step.DescribeUndo();
    }

    public string Redo()
    {
        if (!CanRedo) return null;
        HistoryStep step = TakeLast(undone);
        step.Redo();
        done.Add(step);
        return step.DescribeRedo();
    }

    private static HistoryStep TakeLast(List<HistoryStep> steps)
    {
        HistoryStep step = steps[steps.Count - 1];
        steps.RemoveAt(steps.Count - 1);
        return step;
    }
}
