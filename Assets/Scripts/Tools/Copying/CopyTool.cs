using UnityEngine;

// Copying a piece of the factory and pasting it, or moving it.
// First something is selected with a box or a click (CopySelector), then the copy hangs on the cursor
// until it is placed. Sits on "Construction tools".
public class CopyTool : ConstructionTool
{
    // Copy, Paste or Move. Set it before the tool starts.
    public ConstructionMode Mode { get; set; }

    public bool HasCopy => copy != null;
    public override bool IsBusy => base.IsBusy || (isHoldingCopy && isMoving);

    private BuildCopy copy;         // stays when the tool stops, so it can be pasted again later
    private bool isHoldingCopy;     // it hangs on the cursor
    private bool isMoving;          // the originals go away when the copy is placed
    private bool cameToPaste;       // nothing was selected, so there is no step to go back to
    private string moveResult;      // what the last move did, until the next selection

    private CopySelector selector;
    private WorldSelection Selection => selector.Selection;   // while moving, these are the originals

    // Pasting
    private readonly PastePlan plan = new();
    private readonly PastePreview pastePreview = new();
    private Vector2Int shownOrigin;
    private BuildCopy shownCopy;        // null = nothing is showing
    private bool shownSandbox;          // the mode of the factory
    private int shownRevision;
    private bool isJustPasted;          // nothing hangs on the cursor until it moves on

    private void Awake() => selector = new CopySelector(WorldController, Pointer, Preview);

    public override void StartTool()
    {
        base.StartTool();
        isMoving = Mode == ConstructionMode.Move;
        cameToPaste = Mode == ConstructionMode.Paste && HasCopy;
        moveResult = null;
        if (cameToPaste) HoldCopy();
        else StartSelecting();
    }

    public override void StopTool()
    {
        base.StopTool();
        isHoldingCopy = false;
        isMoving = false;
        ForgetSelection();
    }

    // Keeps holding the copy, unless it belongs to originals that may be gone afterwards
    public override void RestartTool()
    {
        moveResult = null;
        if (isHoldingCopy && !isMoving) HoldCopy();
        else StartSelecting();
    }

    public override void UpdateTool()
    {
        if (isHoldingCopy) UpdatePasting();
        else UpdateSelecting();
    }

    // ---- Selecting ----

    private void StartSelecting()
    {
        isHoldingCopy = false;
        Cost = 0;
        Pointer.DropPress();
        ForgetSelection();
        Preview.Hide();
        XRay.ShowGuides(null);
    }

    private void ForgetSelection()
    {
        selector.Forget();
        shownCopy = null;
        isJustPasted = false;
    }

    private void UpdateSelecting()
    {
        if (Pointer.IsRightClicked)
        {
            if (!Pointer.HasPress)
            {
                Finish();
                return;
            }
            Pointer.DropPress();   // only lets go of the box
        }

        bool isPressed = Pointer.TryStartPress();
        if (isPressed) moveResult = null;
        if (selector.Update(isPressed)) Hint = selector.HasBox ? DescribeBox() : DescribePointed();

        if (!Pointer.HasPress || Pointer.IsButtonDown) return;
        Pointer.DropPress();
        if (Selection.IsEmpty) return;
        copy = new BuildCopy(World, Selection.Builds, Selection.Pipes);
        HoldCopy();
    }

    private string DescribeBox()
    {
        if (Selection.IsEmpty) return "Nothing in this box yet";
        string text = Selection.Builds.Count > 0 ? Count(Selection.Builds.Count, "building") : "";
        if (Selection.Pipes.Count > 0) text += (text == "" ? "" : " and ") + Count(Selection.Pipes.Count, "pipe");
        return text + (isMoving ? ", let go to pick them up" : ", let go to copy");
    }

    private string DescribePointed()
    {
        if (!Selection.IsEmpty)
            return isMoving ? "Click to pick this up, or drag a box over more" : "Click to copy this, or drag a box over more";
        return moveResult ?? (isMoving
            ? "Click something or drag a box to pick it up and move it"
            : "Click something or drag a box to copy it. Ctrl X moves things instead");
    }

    // ---- Pasting ----

    private void HoldCopy()
    {
        isHoldingCopy = true;
        Pointer.DropPress();
        shownCopy = null;
        isJustPasted = false;
        Preview.Hide();
    }

    private void UpdatePasting()
    {
        if (Pointer.IsRightClicked)
        {
            if (cameToPaste) Finish();
            else StartSelecting();
            return;
        }
        if (Pointer.IsRotatePressed) copy = copy.Rotate();
        Pointer.TryStartPress();
        if (!Pointer.TryGetGroundPoint(out Vector3 point)) return;

        Vector2Int origin = ToolPointer.GetOriginAround(point, copy.Size);
        ShowPaste(origin);

        if (!Pointer.HasPress || !Pointer.IsButtonReleased) return;
        Pointer.DropPress();
        if (!Pointer.IsOverHUD && !isJustPasted) Place(origin);
    }

    private void ShowPaste(Vector2Int origin)
    {
        bool isSamePlace = copy == shownCopy && origin == shownOrigin && shownSandbox == World.IsSandbox;
        if (isSamePlace && (isJustPasted || shownRevision == World.Revision)) return;
        isJustPasted = false;
        shownOrigin = origin;
        shownCopy = copy;
        shownSandbox = World.IsSandbox;
        shownRevision = World.Revision;

        plan.Fill(World, copy, origin, isMoving ? Selection.IDs : null);
        pastePreview.Show(World, Preview, XRay, copy, plan, origin);
        Hint = DescribePaste(IsOldPlace(origin));
        Cost = isMoving ? 0 : copy.GetCost() + Costs.OfPipes(World, plan.Cells);
    }

    private string DescribePaste(bool isOldPlace)
    {
        string cancel = cameToPaste ? "right click to stop" : "right click to select something else";
        if (plan.HasWrongMode) return $"The red buildings only work in Sandbox mode, {cancel}";
        if (!plan.Fits) return $"The red parts don't fit here. R to rotate, {cancel}";
        if (isOldPlace) return "Click to leave it where it was";
        return $"Click to {(isMoving ? "move it here" : "paste")}, R to rotate, {cancel}";
    }

    // Putting something back where it was shouldn't empty it
    private bool IsOldPlace(Vector2Int origin) => isMoving && copy.Turns == 0 && origin == copy.Origin;

    private void Place(Vector2Int origin)
    {
        if (!plan.Fits || !World.Wallet.CanPay(Cost)) Effects.Refuse();
        else if (IsOldPlace(origin)) StartSelecting();
        else if (isMoving) Move(origin);
        else Paste(origin);
    }

    private void Paste(Vector2Int origin)
    {
        CopyPlacer.Paste(WorldController, copy, plan, origin);
        // Otherwise the new buildings are covered by a red copy of themselves right away
        isJustPasted = true;
        Preview.Hide();
        XRay.ShowGuides(null);
        Hint = "Pasted. Move the cursor to paste another one";
    }

    private void Move(Vector2Int origin)
    {
        int lostWires = CopyPlacer.Move(WorldController, copy, plan, origin, Selection);
        moveResult = lostWires == 0
            ? "Moved. Click or drag a box to move something else"
            : $"Moved, but {Count(lostWires, "wire")} couldn't reach that far and came off";
        StartSelecting();
    }
}
