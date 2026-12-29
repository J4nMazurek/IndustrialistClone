using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Delete mode
public partial class BuildingSystemController
{
    // What a click or letting go of the box removes. All of it is red.
    private readonly List<Build> doomedBuilds = new();
    private readonly List<Pipe> doomedPipes = new();
    private readonly List<Wire> doomedWires = new();   // only the ones that were picked themselves
    private readonly List<GameObject> doomedModels = new();
    private bool isBoxing;
    private bool hasDeleted;     // so the hint can say how to get it back
    private (int instanceID, int revision)? shownTarget;
    private (Vector2Int min, Vector2Int max, int revision)? shownBox;

    public void StartDeleting()
    {
        StopAll();
        IsDeleting = true;
        hasDeleted = false;
        startFrame = Time.frameCount;
    }

    // Click to delete one thing, or press and drag a box over everything that has to go
    private void UpdateDelete()
    {
        Press press = ReadPress();
        if (RightClicked())
        {
            if (press == Press.None) { Finished?.Invoke(); return; }
            pressedInWorld = false;
            press = Press.None;
        }

        if (press is Press.None or Press.Started) isBoxing = false;
        else if (!isBoxing) isBoxing = HasDragged();

        // A click deletes what was red when it started, even if the mouse slips a little
        if (isBoxing && TryGetPlacementPoint(out Vector3 point)) MarkBox(new CellBox(GetCell(pressPoint), GetCell(point)));
        else if (press is Press.None or Press.Started) MarkPointed();

        if (press == Press.Released) DeleteMarked();
    }

    private void MarkPointed()
    {
        int instanceID = 0;
        if (!PointerOverHUD)
        {
            if (TryGetPointedWire(out Wire pointed)) instanceID = pointed.InstanceID;
            else if (!TryGetHit(out RaycastHit hit) || !worldController.TryGetBuild(hit, out instanceID, out _)) instanceID = 0;
        }

        World world = worldController.world;
        var key = (instanceID, world.Revision);
        if (shownTarget == key) return;
        ClearMarked();
        shownTarget = key;

        Hint = hasDeleted ? "Deleted. Ctrl+Z brings it back"
            : "Click something to delete it, or hold and drag a box";
        if (world.BuildInstances.TryGetValue(instanceID, out Build build))
        {
            doomedBuilds.Add(build);
            Hint = $"Click to delete the {build.Definition.Title}";
            if (build.Wires.Count > 0) Hint += $" and its {Count(build.Wires.Count, "wire")}";
        }
        else if (world.Pipes.TryGetValue(instanceID, out Pipe pipe))
        {
            doomedPipes.Add(pipe);
            Hint = "Click to delete this pipe";
        }
        else if (world.Wires.TryGetValue(instanceID, out Wire wire))
        {
            doomedWires.Add(wire);
            Hint = "Click to delete this wire";
        }
        HighlightMarked();
    }

    private void MarkBox(CellBox box)
    {
        World world = worldController.world;
        var key = (box.Min, box.Max, world.Revision);
        if (shownBox == key) return;
        ClearMarked();
        shownBox = key;

        box.Collect(world, doomedBuilds, doomedPipes);
        // Wires hang over everything, so they only count when there is nothing else to pick
        if (doomedBuilds.Count == 0 && doomedPipes.Count == 0)
            foreach (Wire wire in world.Wires.Values)
                if (PassesOver(wire, box)) doomedWires.Add(wire);

        string found = doomedWires.Count > 0 ? Count(doomedWires.Count, "wire")
            : doomedPipes.Count == 0 ? Count(doomedBuilds.Count, "building")
            : doomedBuilds.Count == 0 ? Count(doomedPipes.Count, "pipe")
            : $"{Count(doomedBuilds.Count, "building")} and {Count(doomedPipes.Count, "pipe")}";
        bool isEmpty = doomedBuilds.Count + doomedPipes.Count + doomedWires.Count == 0;
        Hint = isEmpty ? "Nothing in the box" : $"{found}, release to delete, right click to cancel";

        PP.ShowBox(box, true);
        HighlightMarked();
    }

    private static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number} {thing}s";

    private static bool PassesOver(Wire wire, CellBox box)
    {
        if (wire.Strands.Count == 0) return false;
        (Vector3 from, Vector3 to) = wire.Strands[wire.Strands.Count / 2];
        int steps = Mathf.CeilToInt(wire.Length * 2f) + 1;   // every half metre
        for (int i = 0; i <= steps; i++)
            if (box.Touches(GetCell(Vector3.Lerp(from, to, i / (float)steps)), Vector2Int.one)) return true;
        return false;
    }

    // The wires of a building go with it, so they turn red too
    private void HighlightMarked()
    {
        foreach (Build build in doomedBuilds)
        {
            Add(build.InstanceID);
            foreach (Wire wire in build.Wires) Add(wire.InstanceID);
        }
        foreach (Pipe pipe in doomedPipes) Add(pipe.InstanceID);
        foreach (Wire wire in doomedWires) Add(wire.InstanceID);
        PP.HighlightAll(doomedModels);

        void Add(int instanceID)
        {
            if (worldController.TryGetModel(instanceID, out GameObject model)) doomedModels.Add(model);
        }
    }

    private void DeleteMarked()
    {
        PP.Hide();
        if (doomedModels.Count > 0) hasDeleted = true;
        foreach (Wire wire in doomedWires) worldController.Remove(wire.InstanceID);
        foreach (Build build in doomedBuilds) worldController.Remove(build.InstanceID);
        foreach (Pipe pipe in doomedPipes) worldController.Remove(pipe.InstanceID);
        ClearMarked();
    }

    // Leaves the red as it is, because the next thing that gets marked replaces it
    private void ClearMarked()
    {
        doomedBuilds.Clear();
        doomedPipes.Clear();
        doomedWires.Clear();
        doomedModels.Clear();
        if (shownBox != null && !isBoxing) PP.ShowBox(null);
        shownBox = null;
        shownTarget = null;
    }

    public void StopDeleting()
    {
        IsDeleting = isBoxing = pressedInWorld = false;
        if (!PP) return;
        ClearMarked();
        PP.Hide();
    }
}
