using System;
using System.Collections.Generic;
using UnityEngine;

// Laying data cables. Click a building and pick one of its signals, then do the same with another. It doesn't matter
// which one tells and which one listens, the HUD only shows what fits (SignalsView). With shift held the next cable
// starts at the same signal. Sits on "Construction tools".
public class DataTool : ConstructionTool
{
    public event Action<Build> SignalsWanted;   // the HUD opens the panel to pick one

    // Where the cable in hand begins, null = there is none
    public DataEnd? Start { get; private set; }
    public bool StartsAtInput { get; private set; }

    public override XRayFocus Focus => XRayFocus.Data;
    public override bool IsBusy => Start != null;

    private readonly List<GameObject> marked = new();
    private Build shown;

    public override void StopTool()
    {
        base.StopTool();
        Drop();
        Mark(null);
    }

    public override void UpdateTool()
    {
        PressState press = Pointer.ReadPress();
        if (Pointer.IsRightClicked)
        {
            if (Start == null)
            {
                Finish();
                return;
            }
            Drop();
        }

        Build pointed = Pointer.IsOverHUD ? null : FindPointed();
        Mark(pointed);
        ShowCable(pointed);
        Hint = Describe(pointed);
        Cost = Start is DataEnd start && pointed != null && !IsTooFar(pointed) ? Costs.OfDataWire(start.Build, pointed) : 0;
        if (press != PressState.Started) return;
        if (pointed != null && !IsTooFar(pointed)) SignalsWanted?.Invoke(pointed);
        else Effects.Refuse();
    }

    private bool IsTooFar(Build pointed) => Start is DataEnd start && DataWire.IsTooFar(start.Build, pointed);

    private Build FindPointed()
    {
        if (!World.Builds.TryGetValue(Pointer.GetPointedID(), out Build build) &&
            !(Pointer.TryGetGroundPoint(out Vector3 point) && World.TryGetBuild(GridMath.GetCell(point), out build))) return null;
        return build.Board.Signals.Count > 0 ? build : null;
    }

    // From the panel. The first one starts a cable and the second one finishes it.
    public void Pick(DataEnd end)
    {
        if (!end.TryGetSignal(out Signal signal)) return;
        if (Start is not DataEnd start)
        {
            Start = end;
            StartsAtInput = !DataWires.CanRead(signal);
            return;
        }

        bool isDone = StartsAtInput ? WorldController.TryConnect(end, start, out _) : WorldController.TryConnect(start, end, out _);
        if (!isDone) Effects.Refuse();
        else if (!Pointer.IsChainHeld) Drop();
    }

    // Something that can be read and set, like a switch, starts as the one that tells. This is for the other way.
    public void StartAtInput(DataEnd end)
    {
        Start = end;
        StartsAtInput = true;
    }

    private void Drop()
    {
        Start = null;
        StartsAtInput = false;
        if (XRay) XRay.ShowCable(null);
    }

    private void Mark(Build build)
    {
        if (shown == build) return;
        shown = build;
        marked.Clear();
        if (build != null && WorldController.Models.TryGetModel(build.InstanceID, out GameObject model)) marked.Add(model);
        if (!Preview) return;
        if (marked.Count > 0) Preview.Highlight(marked, false);
        else Preview.HideHighlight();
    }

    private void ShowCable(Build pointed)
    {
        if (Start is not DataEnd start) return;
        if (pointed != null) XRay.ShowCable(DataRoute.Between(start, pointed));
        else if (Pointer.TryGetGroundPoint(out Vector3 point)) XRay.ShowCable(DataRoute.Between(start, point));
    }

    private string Describe(Build pointed)
    {
        if (Start is not DataEnd start || !start.TryGetSignal(out Signal signal))
            return pointed != null ? $"Click to see the signals of the {pointed.Definition.Title}" : "Click a building to pick one of its signals";
        string name = $"{start.Build.Definition.Title}: {signal.Name}";
        if (pointed == null) return StartsAtInput ? $"Click what tells {name}" : $"Click what listens to {name}";
        float length = DataWire.GetLength(start.Build, pointed), reach = DataWire.GetReach(start.Build, pointed);
        if (length > reach) return $"Too far: {length:0} m, and a cable here reaches {reach:0} m. Put a Relay in between, that reaches further";
        return $"Click to connect {name} with the {pointed.Definition.Title} ({length:0} of {reach:0} m)";
    }
}
