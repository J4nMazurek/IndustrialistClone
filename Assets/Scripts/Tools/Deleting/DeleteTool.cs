using UnityEngine;

// Deleting: click one thing, or press and drag a box over everything that has to go. What would go is red.
// Sits on "Construction tools".
public class DeleteTool : ConstructionTool
{
    [SerializeField] private WirePicker wirePicker = new();
    [Tooltip("How far apart the spots are where a wire is checked against the box, in metres.")]
    [SerializeField, Min(0.05f)] private float wireCheckDistance = 0.5f;

    private readonly WorldSelection doomed = new();   // what a click or letting go of the box removes
    private bool isBoxing;
    private bool hasDeleted;        // so the hint can say how to get it back

    // What is red now was worked out for one of these two
    private int? shownID;           // 0 = nothing under the cursor
    private CellBox? shownBox;
    private int shownRevision;

    public override void StartTool()
    {
        base.StartTool();
        hasDeleted = false;
    }

    public override void StopTool()
    {
        base.StopTool();
        isBoxing = false;
        ForgetDoomed();
    }

    public override void UpdateTool()
    {
        if (!TryReadPress(out PressState press)) return;

        bool isHolding = press is PressState.Held or PressState.Released;
        isBoxing = isHolding && (isBoxing || Pointer.HasDragged());

        // A click deletes what was red when it started, even if the mouse slips a little
        if (isBoxing && Pointer.TryGetGroundPoint(out Vector3 point))
            MarkBox(new CellBox(GridMath.GetCell(Pointer.PressPoint), GridMath.GetCell(point)));
        else if (!isHolding) MarkPointed();

        if (press == PressState.Released) DeleteDoomed();
    }

    // ---- One thing ----

    private void MarkPointed()
    {
        int instanceID = Pointer.IsOverHUD ? 0 : GetPointedID();
        if (shownID == instanceID && shownRevision == World.Revision) return;

        if (shownBox != null) Preview.HideBox();
        ForgetDoomed();
        shownID = instanceID;
        shownRevision = World.Revision;
        doomed.Pick(World, instanceID);
        HighlightDoomed();
        Hint = DescribePointed();
    }

    // Wires hang over everything, so they go before what is behind them
    private int GetPointedID() => wirePicker.TryFind(World, out Wire wire) ? wire.InstanceID : Pointer.GetPointedID();

    private string DescribePointed()
    {
        if (doomed.Pipes.Count > 0) return "Click to delete this pipe";
        if (doomed.Wires.Count > 0) return "Click to delete this wire";
        if (doomed.Builds.Count > 0)
        {
            Build build = doomed.Builds[0];
            string text = $"Click to delete the {build.Definition.Title}";
            return build.Wires.Count == 0 ? text : $"{text} and its {Count(build.Wires.Count, "wire")}";
        }
        return hasDeleted ? "Deleted. Ctrl+Z brings it back" : "Click something to delete it, or hold and drag a box";
    }

    // ---- A box ----

    private void MarkBox(CellBox box)
    {
        if (shownBox is CellBox shown && shown.IsSameAs(box) && shownRevision == World.Revision) return;

        ForgetDoomed();
        shownBox = box;
        shownRevision = World.Revision;
        doomed.Pick(World, box);
        if (doomed.IsEmpty) AddWiresOver(box);   // they hang over everything, so only when there is nothing else
        Preview.ShowBox(box, true);
        HighlightDoomed();
        Hint = DescribeBox();
    }

    private void AddWiresOver(CellBox box)
    {
        foreach (Wire wire in World.Wires.Values)
            if (PassesOver(wire, box)) doomed.Add(wire);
    }

    // Follows the middle one if the wire looks like several side by side
    private bool PassesOver(Wire wire, CellBox box)
    {
        if (wire.Strands.Count == 0) return false;
        (Vector3 from, Vector3 to) = wire.Strands[wire.Strands.Count / 2];
        int steps = Mathf.CeilToInt(wire.Length / wireCheckDistance) + 1;
        for (int step = 0; step <= steps; step++)
        {
            Vector3 point = Vector3.Lerp(from, to, step / (float)steps);
            if (box.Contains(GridMath.GetCell(point))) return true;
        }
        return false;
    }

    private string DescribeBox()
    {
        if (doomed.IsEmpty) return "Nothing in the box";
        return $"{DescribeDoomed()}, release to delete, right click to cancel";
    }

    private string DescribeDoomed()
    {
        if (doomed.Wires.Count > 0) return Count(doomed.Wires.Count, "wire");
        if (doomed.Pipes.Count == 0) return Count(doomed.Builds.Count, "building");
        if (doomed.Builds.Count == 0) return Count(doomed.Pipes.Count, "pipe");
        return $"{Count(doomed.Builds.Count, "building")} and {Count(doomed.Pipes.Count, "pipe")}";
    }

    // ---- Shared ----

    private void HighlightDoomed()
    {
        doomed.FindModels(WorldController.Models, true);
        Preview.Highlight(doomed.Models, true);
    }

    private void DeleteDoomed()
    {
        Preview.Hide();
        if (!doomed.IsEmpty) hasDeleted = true;
        foreach (Wire wire in doomed.Wires) WorldController.Remove(wire.InstanceID);
        foreach (Build build in doomed.Builds) WorldController.Remove(build.InstanceID);
        foreach (Pipe pipe in doomed.Pipes) WorldController.Remove(pipe.InstanceID);
        ForgetDoomed();
    }

    // Leaves the red as it is, because the next thing that gets marked replaces it
    private void ForgetDoomed()
    {
        doomed.Clear();
        shownID = null;
        shownBox = null;
    }
}
