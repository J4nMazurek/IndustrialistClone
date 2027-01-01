using System;
using UnityEngine;

// Placing buildings: click for one, or press and drag for a row.
// BuildRow works out where they go and BuildRowPreview shows it. Sits on "Construction tools".
public class BuildTool : ConstructionTool
{
    [Tooltip("Slides the preview next to a building instead of overlapping it, as long as the cursor is on free ground.")]
    [SerializeField] private bool slideBesideBuildings = true;
    [Tooltip("The most buildings one drag can place.")]
    [SerializeField, Min(1)] private int longestRow = 100;

    // What the row in the preview was worked out from
    private readonly struct RowState
    {
        private readonly Vector2Int start;
        private readonly Vector2Int pull;
        private readonly int rotation;
        private readonly BuildDefinition definition;
        private readonly bool isChained;
        private readonly Build source;
        private readonly Build target;
        private readonly int revision;
        private readonly long payable;   // how many of them there is money for
        private readonly bool isSandbox;

        public RowState(BuildRow row, World world, int longestRow)
        {
            start = row.Start;
            pull = row.Pull;
            rotation = row.Rotation;
            definition = row.Definition;
            isChained = row.IsChained;
            source = row.Source;
            target = row.Target;
            revision = world.Revision;
            isSandbox = world.IsSandbox;
            payable = world.Wallet.IsFree ? longestRow : Math.Min(longestRow, world.Wallet.Money / Math.Max(1, row.Definition.Price));
        }

        public bool IsSameAs(RowState other) =>
            start == other.start && pull == other.pull && rotation == other.rotation && definition == other.definition &&
            isChained == other.isChained && source == other.source && target == other.target && revision == other.revision &&
            payable == other.payable && isSandbox == other.isSandbox;
    }

    public event Action<Build> Placed;   // once for a row, with its last one

    // Set it before the tool starts
    public BuildDefinition Building { get; set; }

    private readonly BuildRow row = new();
    private readonly BuildRowPreview rowPreview = new();
    private readonly FixtureFitter fitter = new();
    private RowState? shownRow;   // null = nothing is showing
    private Vector2Int? turnedCell;   // where the player turned a fixture, so it stays that way there
    private bool isTurnedByHand;  // since the press, so a row of poles leaves it alone

    public override void StartTool()
    {
        base.StartTool();
        row.Definition = Building;
        turnedCell = null;
    }

    // The pipe that fixtures are for on ground without one
    public void SetPipe(ResourceKind kind, int tier)
    {
        fitter.Kind = kind;
        fitter.Tier = tier;
    }

    public override void StopTool()
    {
        base.StopTool();
        row.Forget();
        shownRow = null;
    }

    public override void UpdateTool()
    {
        if (!TryReadPress(out PressState press)) return;

        bool isDragging = press is PressState.Held or PressState.Released;
        if (Pointer.IsRotatePressed) Turn(isDragging);

        if (press == PressState.Started) isTurnedByHand = false;
        row.Pull = Vector2Int.zero;
        row.Target = null;
        if (isDragging) DragRow();
        else if (!TryAim())   // nothing is pressed yet, so it follows the cursor
        {
            HideRow();
            return;
        }

        row.IsChained = Pointer.IsChainHeld;
        ShowRow();
        if (press == PressState.Released) PlaceRow();
    }

    private void Turn(bool isDragging)
    {
        if (Building.IsFixture)
        {
            row.Rotation = FixtureFitter.GetNextRotation(World, row.Definition, row.Start, row.Rotation);
            turnedCell = row.Start;
            return;
        }
        isTurnedByHand = true;
        Vector2Int oldSize = row.Size;
        row.Rotation = (row.Rotation + 1) % 4;
        if (isDragging) row.Start += (oldSize - row.Size) / 2;   // turns around its middle
    }

    private bool TryAim()
    {
        if (Pointer.IsOverHUD || !Pointer.TryGetGroundPoint(out Vector3 point)) return false;
        row.Start = FindOrigin(point);
        if (Building.IsJunction) TurnToFit(point);
        if (Building.IsFixture) FitFixture();
        FindSource(GridMath.GetCell(point));
        return true;
    }

    // Its rotation follows the flow until the player turns it
    private void FitFixture()
    {
        row.Definition = fitter.GetVersion(World, Building, row.Start);
        bool isTurnedHere = turnedCell == row.Start && World.CanPlace(row.Definition, row.Rotation, row.Start);
        if (isTurnedHere) return;
        turnedCell = null;
        row.Rotation = fitter.GetRotation(World, row.Definition, row.Start, row.Rotation);
    }

    // On a pipe an item and fluid junction only fits one way
    private void TurnToFit(Vector3 cursor)
    {
        if (World.CanPlace(Building, row.Rotation, row.Start)) return;

        int rotation = row.Rotation;
        row.Rotation = (rotation + 1) % 4;
        Vector2Int turned = FindOrigin(cursor);
        if (World.CanPlace(Building, row.Rotation, turned)) row.Start = turned;
        else row.Rotation = rotation;
    }

    // Bottom-left cell of the building under the cursor. Slides to the closest free spot that still covers
    // the cursor's cell, if there is one.
    private Vector2Int FindOrigin(Vector3 cursor)
    {
        Vector2Int size = row.Size;
        Vector2Int origin = ToolPointer.GetOriginAround(cursor, size);
        if (!slideBesideBuildings || World.CanPlace(Building, row.Rotation, origin)) return origin;

        Vector2Int best = origin;
        float bestDistance = float.MaxValue;
        // Half the footprint is enough to clear a neighbour when the cursor is on free ground
        Vector2Int range = size / 2;
        for (int x = -range.x; x <= range.x; x++)
            for (int y = -range.y; y <= range.y; y++)
            {
                Vector2Int candidate = origin + new Vector2Int(x, y);
                Vector2 offset = candidate + (Vector2)size * 0.5f - new Vector2(cursor.x, cursor.z);
                if (offset.sqrMagnitude >= bestDistance || !World.CanPlace(Building, row.Rotation, candidate)) continue;
                best = candidate;
                bestDistance = offset.sqrMagnitude;
            }
        return best;
    }

    private void FindSource(Vector2Int cell)
    {
        row.Source = TryGetWired(cell, out Build source) ? source : null;
        // Dragging away from one of the same kind carries on its row, so line up with it
        bool isSameKind = World.TryGetBuild(cell, out Build build) && build.Definition == Building && build.Size == row.Size;
        if (isSameKind && (row.IsPole || !World.CanPlace(Building, row.Rotation, row.Start))) row.Start = build.Position;
    }

    private void DragRow()
    {
        if (!Pointer.HasDragged() || !Pointer.TryGetGroundPoint(out Vector3 point)) return;
        row.Pull = GetPull(point - Pointer.PressPoint);
        if (row.Pull == Vector2Int.zero) return;
        if (row.IsPole && !isTurnedByHand) row.TurnAcross();

        Vector2Int endCell = row.Start + row.Pull + row.Size / 2;
        if (TryGetWired(endCell, out Build end) && end != row.Source) row.Target = end;
    }

    // Rows only go along one axis, the one that was dragged furthest
    private static Vector2Int GetPull(Vector3 dragged) => Mathf.Abs(dragged.x) >= Mathf.Abs(dragged.z)
        ? new Vector2Int(Mathf.RoundToInt(dragged.x), 0)
        : new Vector2Int(0, Mathf.RoundToInt(dragged.z));

    // Something in this cell that the pole in hand could be wired to
    private bool TryGetWired(Vector2Int cell, out Build build)
    {
        build = null;
        if (!row.IsPole || !World.TryGetBuild(cell, out build)) return false;
        Build pole = Build.NotInWorld(Building, cell, row.Rotation);
        return WireRules.Check(WirePick.AllOf(build), WirePick.AllOf(pole)) is WireProblem.None or WireProblem.TooFar;
    }

    private void ShowRow()
    {
        RowState state = new(row, World, longestRow);
        if (shownRow is RowState shown && shown.IsSameAs(state)) return;
        shownRow = state;

        row.Fill(World, longestRow);
        rowPreview.Show(row, World, Preview, XRay);
        Hint = rowPreview.Describe(row);
        Cost = rowPreview.Cost;
    }

    private void HideRow()
    {
        if (shownRow == null) return;
        shownRow = null;
        Cost = 0;
        Preview.Hide();
        XRay.ShowGuides(null);
        XRay.ShowDirections(null);
    }

    private void PlaceRow()
    {
        Build previous = row.FindFirstLink(World);
        bool isOnlyWire = row.Origins.Count == 0;
        bool hasPlaced = false;
        foreach (Vector2Int origin in row.Origins)
        {
            if (!WorldController.TryPlace(row.GetDefinition(origin), row.Rotation, origin, out Build placed)) continue;
            hasPlaced = true;
            if (previous != null) Connect(previous, placed);
            previous = row.IsWiredTogether ? placed : null;
            row.LastPlaced = placed;
        }
        if (row.Target != null && previous != null) Connect(previous, row.Target);
        if (hasPlaced) Placed?.Invoke(row.LastPlaced);
        else if (!isOnlyWire) Effects.Refuse();
    }

    // Two that follow each other in the row
    private void Connect(Build first, Build next)
    {
        if (WireRules.IsBackwards(first, next, row.IsBackwards)) WorldController.TryConnect(next, first);
        else WorldController.TryConnect(first, next);
    }
}
