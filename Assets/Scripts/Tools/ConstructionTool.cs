using UnityEngine;

// Base of the construction tools. ConstructionTools calls these functions on the active one.
public abstract class ConstructionTool : MonoBehaviour
{
    [SerializeField] private ConstructionTools tools;

    // What a click does right now, or why it can't
    public string Hint { get; protected set; } = "";

    public virtual XRayFocus Focus => XRayFocus.All;

    // Something is half done. Undo then only cancels that.
    public virtual bool IsBusy => Pointer.IsHolding;

    protected WorldController WorldController => tools.WorldController;
    protected World World => tools.World;
    protected ToolPointer Pointer => tools.Pointer;
    protected PlacementPreview Preview => tools.Preview;
    protected PlacementEffects Effects => tools.Effects;
    protected XRayView XRay => tools.XRay;

    public virtual void StartTool()
    {
        Hint = "";
        Pointer.IgnoreClicksThisFrame();
    }

    // Every frame while it is the active tool and no panel is open
    public abstract void UpdateTool();

    // Forgets everything half done and clears what it was showing
    public virtual void StopTool()
    {
        Pointer.DropPress();
        // When the scene closes, these can be gone before the tool stops
        if (Preview) Preview.Hide();
        if (!XRay) return;
        XRay.ShowGuides(null);
        XRay.LightUp(null);
        XRay.ShowDirections(null);
    }

    // Before something is undone, because buildings that the tool remembers may be gone afterwards
    public virtual void RestartTool()
    {
        StopTool();
        StartTool();
    }

    // How the left button is going. A right click cancels that press, and without one the player is done with the tool.
    // False if the tool ended, then return right away.
    protected bool TryReadPress(out PressState press)
    {
        press = Pointer.ReadPress();
        if (!Pointer.IsRightClicked) return true;
        if (press == PressState.None)
        {
            Finish();
            return false;
        }
        Pointer.DropPress();
        press = PressState.None;
        return true;
    }

    // Hangs a wire and turns the wires that keep the first power of a line from getting to its machines
    protected bool TryConnect(Build from, Build to)
    {
        if (!WorldController.TryConnect(from, to, out Wire wire)) return false;
        foreach (Wire stuck in WireDirection.FindStuck(wire)) WorldController.TurnAround(stuck);
        return true;
    }

    // The player is done with this tool. It is stopped right away, so return after calling this.
    protected void Finish() => tools.Finish();

    // "1 pipe" or "3 pipes"
    public static string Count(int number, string thing) => number == 1 ? $"1 {thing}" : $"{number} {thing}s";
}
