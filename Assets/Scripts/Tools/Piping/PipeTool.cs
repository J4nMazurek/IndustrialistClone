using UnityEngine;

// Drawing pipes. There are two ways, and both start by pressing on the first cell: hold and drag to draw the line,
// or let go and click a second cell to connect the two. Clicking a pipe of a lower tier upgrades it instead.
// With shift held every further click is a corner. Letting go of shift places the whole line.
// PipeDraft holds the line so far. Sits on "Construction tools".
public class PipeTool : ConstructionTool
{
    [Tooltip("While drawing a pipe over a machine, only ports this close to the cursor are used, in metres.")]
    [SerializeField, Min(0f)] private float portSnapDistance = 1.5f;

    [Tooltip("Seconds the mouse has to stand still before it also looks for a long way around. A click does so at once.")]
    [SerializeField, Min(0f)] private float farSearchDelay = 0.15f;

    // What the line in the preview was worked out from
    private readonly struct LineState
    {
        private readonly Vector2Int start;
        private readonly Vector2Int end;
        private readonly bool isChainHeld;
        private readonly int draftRevision;

        public LineState(Vector2Int start, Vector2Int end, PipeDraft draft, bool isChainHeld)
        {
            this.start = start;
            this.end = end;
            this.isChainHeld = isChainHeld;
            draftRevision = draft.Revision;
        }

        public bool IsSameAs(LineState other) =>
            start == other.start && end == other.end && isChainHeld == other.isChainHeld &&
            draftRevision == other.draftRevision;
    }

    public override XRayFocus Focus => XRayFocus.Pipes;
    public override bool IsBusy => base.IsBusy || HasStart;

    private bool HasStart => draft.Path.Count > 0;

    private readonly PipeLinePreview linePreview = new();
    private PipeDraft draft;
    private bool isDrawing;        // the button is still held since the start
    private bool hasDrawn;         // the cursor has left the first cell since then
    private LineState? shownLine;  // null = nothing is showing
    private bool isLineValid;      // the line in the preview can be placed
    private bool hasLookedFar;     // for this line, or it wasn't needed
    private float standsSince;     // when the cursor got to the end of this line
    private (Vector2Int cell, int worldRevision, int draftRevision)? unreachable;   // where drawing got stuck

    // Under the cursor
    private Vector2Int cell;
    private bool hasCell;
    private bool isCellUsable;         // a line can start or end there

    private void Awake() => draft = new PipeDraft(WorldController);

    // Which pipe to place. Lines that start or end at a port or pipe take over its kind.
    public void SetPipe(ResourceKind kind, int tier) => draft.Choose(kind, tier);

    public override void StopTool()
    {
        base.StopTool();
        CancelLine();
    }

    public override void UpdateTool()
    {
        if (Pointer.IsRightClicked)
        {
            if (!HasStart)
            {
                Finish();
                return;
            }
            CancelLine();
        }
        if (isDrawing && !Pointer.HasPress) CancelLine();   // a panel or another window cut it short
        if (Pointer.IsRotatePressed) draft.BendOtherWay();

        FindCell();
        bool isPressed = Pointer.TryStartPress();

        if (!HasStart) ChooseStart(isPressed);
        else if (isDrawing) Draw();
        else if (draft.Path.Count > 1 && !Pointer.IsChainHeld) FinishCorners();
        else if (hasCell) ChooseEnd();
    }

    private void FindCell()
    {
        hasCell = Pointer.TryGetGroundPoint(out Vector3 point);
        isCellUsable = hasCell && PipeCellFinder.TryFind(World, draft, point, isDrawing, portSnapDistance, out cell);
    }

    // ---- The first cell ----

    private void ChooseStart(bool isPressed)
    {
        if (!hasCell || Pointer.IsOverHUD)
        {
            Hint = PipeHints.Start;
            HideLine();
            return;
        }

        TryFindLine(cell, cell);   // a single pipe, for the preview and for JoinsSomething
        // Without a way out there is no line to start. The cell can still close a gap on its own.
        bool isBoxedIn = isCellUsable && World.IsBoxedIn(cell, draft.GetPipe(draft.Kind));
        bool canStart = isBoxedIn ? draft.JoinsSomething(cell) : isCellUsable;
        if (ShowLine(cell, cell, canStart)) Hint = PipeHints.DescribeStart(World, draft, cell, canStart, isBoxedIn);

        if (!isPressed) return;
        if (!canStart) Effects.Refuse();
        else if (isBoxedIn) PlaceLine(isLineValid);
        else
        {
            draft.Start(cell);
            isDrawing = true;
        }
    }

    // ---- Drawing with the button held ----

    private void Draw()
    {
        if (hasCell && isCellUsable && !Pointer.IsOverHUD && cell != draft.End)
        {
            hasDrawn = true;
            FollowCursor();
        }

        bool isReleased = !Pointer.IsButtonDown;
        // A quick click may slip into the next cell, that still counts as a click
        bool isClick = !hasDrawn || (draft.Path.Count <= 2 && Pointer.IsQuickPress);
        if (isReleased && isClick) FinishClick();
        else if (isReleased && draft.Path.Count == 1) CancelLine();   // dragged back to the start
        else
        {
            ShowDrawnLine();
            if (!isReleased) return;
            PlaceLine(isLineValid);
            CancelLine();   // also if it wasn't possible, because the button is up
        }
    }

    // Looking for a way to a cell that can't be reached takes long, so it only tries again after something changed
    private void FollowCursor()
    {
        if (unreachable == (cell, World.Revision, draft.Revision)) return;
        draft.ExtendTo(cell);
        if (draft.End != cell) unreachable = (cell, World.Revision, draft.Revision);
    }

    // It was only a click, so the end is still to come. On a pipe of a lower tier it is an upgrade.
    private void FinishClick()
    {
        draft.Start(draft.Path[0]);
        isDrawing = false;
        hasDrawn = false;

        bool canUpgrade = !Pointer.IsChainHeld && World.TryGetPipe(draft.Path[0], out Pipe pipe) &&
            pipe.CanUpgradeTo(draft.GetPipe(pipe.Kind));
        if (canUpgrade) PlaceLine(draft.TryPlanPath());
    }

    private void ShowDrawnLine()
    {
        Vector2Int start = draft.Path[0];
        if (IsShown(start, draft.End)) return;

        isLineValid = draft.TryPlanPath();
        bool isOnlyStart = draft.Path.Count == 1;
        ShowLine(start, draft.End, isLineValid || isOnlyStart);
        Hint = PipeHints.DescribeDrawing(isOnlyStart, isLineValid);
        if (isLineValid && !isOnlyStart) WarnForWaste(draft.End);
    }

    // ---- Clicking the end, or a corner with shift ----

    private void ChooseEnd()
    {
        Vector2Int last = draft.End;
        bool isValid = isCellUsable && TryFindLine(last, cell);
        bool isLast = cell == last;
        if (ShowLine(last, cell, isValid || isLast))
        {
            Hint = PipeHints.DescribeEnd(World, draft, cell, isValid, Pointer.IsChainHeld);
            if (isValid && !isLast) WarnForWaste(cell);
        }

        if (!Pointer.IsButtonReleased || !Pointer.HasPress || Pointer.IsOverHUD) return;
        if (isLast && !isValid) CancelLine();   // clicked the same pipe again
        else if (isValid && !isLast && Pointer.IsChainHeld) draft.KeepLineAsPath();   // it is a corner
        else PlaceLine(isValid);
    }

    // Let go of shift, so the line ends at the last corner
    private void FinishCorners()
    {
        if (draft.TryPlanPath()) PlaceLine(true);
        else CancelLine();
    }

    // ---- Shared ----

    private void WarnForWaste(Vector2Int end) => Hint = WasteHints.Find(World, draft.Path[0], end, draft.Kind) ?? Hint;

    private bool IsShown(Vector2Int start, Vector2Int end) =>
        shownLine is LineState shown && shown.IsSameAs(new LineState(start, end, draft, Pointer.IsChainHeld));

    // The automatic route, unless it is showing already because the cursor is still in the same cell
    private bool TryFindLine(Vector2Int start, Vector2Int end)
    {
        if (!IsShown(start, end))
        {
            isLineValid = draft.TryPlanRoute(start, end, false);
            hasLookedFar = isLineValid;
            standsSince = Time.unscaledTime;
        }

        bool isAsked = Pointer.IsButtonReleased || Time.unscaledTime - standsSince >= farSearchDelay;
        if (hasLookedFar || !isAsked) return isLineValid;

        hasLookedFar = true;
        isLineValid = draft.TryPlanRoute(start, end, true);
        shownLine = null;   // shows it again
        return isLineValid;
    }

    // False if it was showing already
    private bool ShowLine(Vector2Int start, Vector2Int end, bool isValid)
    {
        if (IsShown(start, end)) return false;
        shownLine = new LineState(start, end, draft, Pointer.IsChainHeld);

        // Nothing fits between them, so only show the two ends in red, and what leads up to the last corner
        if (!isValid) draft.PlanOnlyEnds(start, end, !isDrawing);
        linePreview.Show(World, Preview, draft.Plan, start, end, isValid);
        Cost = isValid ? Costs.OfPipes(World, draft.Plan) : 0;
        return true;
    }

    private void HideLine()
    {
        if (shownLine == null) return;
        shownLine = null;
        Cost = 0;
        Preview.Hide();
    }

    private void PlaceLine(bool isValid)
    {
        if (isValid && WorldController.PlacePipes(draft.Plan)) CancelLine();
        else Effects.Refuse();   // keeps the start, so another end can be picked
    }

    private void CancelLine()
    {
        draft.Clear();
        isDrawing = false;
        hasDrawn = false;
        Pointer.DropPress();
    }
}
