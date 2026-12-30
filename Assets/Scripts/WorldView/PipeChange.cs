using System.Collections.Generic;
using UnityEngine;

// One line of pipes that was placed: what every cell was before and after it, so undo and redo can switch between them.
public class PipeChange
{
    private class ChangedCell
    {
        public Vector2Int Cell;
        public Pipe Pipe;
        public PlannedPipe Before;   // without a definition if there was no pipe
        public PlannedPipe After;

        public bool IsNew => Before.Definition == null;
    }

    private readonly WorldController worldController;
    private readonly List<ChangedCell> changes = new();

    public int AddedCount { get; private set; }

    private World World => worldController.World;

    // Make it before the plan is placed, or it can't see how things were
    public PipeChange(WorldController worldController, Dictionary<Vector2Int, PlannedPipe> plan)
    {
        this.worldController = worldController;
        foreach ((Vector2Int cell, PlannedPipe after) in plan)
        {
            PlannedPipe before = World.TryGetPipe(cell, out Pipe pipe)
                ? new PlannedPipe(pipe.Definition, pipe.Connections)
                : default;
            changes.Add(new ChangedCell { Cell = cell, Before = before, After = after });
        }
    }

    // Call it right after the plan is placed
    public void FindPlacedPipes()
    {
        foreach (ChangedCell change in changes)
        {
            World.TryGetPipe(change.Cell, out change.Pipe);
            if (change.IsNew) AddedCount++;
        }
    }

    public void Undo()
    {
        bool wasOnlyUpgrade = !changes.Exists(change => change.IsNew);
        foreach (ChangedCell change in changes)
        {
            if (change.IsNew) worldController.RemoveWithoutUndo(change.Pipe);
            else World.SetPipe(change.Pipe, change.Before);
            if (wasOnlyUpgrade) worldController.ShowPipePlaced(change.Pipe);
        }
        RefreshModels();
    }

    public void Redo()
    {
        // All of them have to be there before they can be joined
        foreach (ChangedCell change in changes)
            if (change.IsNew) worldController.RestoreWithoutUndo(change.Pipe);
        foreach (ChangedCell change in changes)
        {
            World.SetPipe(change.Pipe, change.After);
            if (!change.IsNew) worldController.ShowPipePlaced(change.Pipe);
        }
        RefreshModels();
    }

    public void RefreshModels()
    {
        foreach (ChangedCell change in changes) worldController.Models.MarkChanged(change.Pipe);
    }
}
