using UnityEngine;

// Picks what CopyTool copies or moves: what is under the cursor, or everything in a box.
public class CopySelector
{
    // A quick click may slip into the next cell. A box of this many cells wide is then still a click.
    private const int SlippedClickSize = 2;

    public WorldSelection Selection { get; } = new();
    public bool HasBox => shownBox != null;

    private readonly WorldController worldController;
    private readonly ToolPointer pointer;
    private readonly PlacementPreview preview;

    private Vector2Int boxStart;
    private Vector2Int boxEnd;

    // What the selection was worked out for
    private bool isShown;
    private CellBox? shownBox;
    private int shownID;         // under the cursor, without a box
    private int shownRevision;

    private World World => worldController.World;

    public CopySelector(WorldController worldController, ToolPointer pointer, PlacementPreview preview)
    {
        this.worldController = worldController;
        this.pointer = pointer;
        this.preview = preview;
    }

    public void Forget()
    {
        Selection.Clear();
        isShown = false;
    }

    // Every frame while something is being selected. isPressed = the button just went down.
    // True if there may be something else to tell the player.
    public bool Update(bool isPressed)
    {
        if (pointer.TryGetGroundPoint(out Vector3 point)) boxEnd = GridMath.GetCell(point);
        if (isPressed)
        {
            boxStart = boxEnd;
            isShown = false;
        }

        CellBox? box = GetBox();
        int pointedID = box == null && !pointer.IsOverHUD ? pointer.GetPointedID() : 0;
        if (IsShown(box, pointedID)) return false;
        Show(box, pointedID);
        return true;
    }

    // Null while it is only a click, which picks what the cursor is on. A box may end over the HUD.
    // Opening a panel drops the press, and the box with it.
    private CellBox? GetBox()
    {
        if (!pointer.HasPress || boxStart == boxEnd) return null;
        CellBox box = new(boxStart, boxEnd);
        bool isSmall = box.Size.x <= SlippedClickSize && box.Size.y <= SlippedClickSize;
        return isSmall && pointer.IsQuickPress ? null : box;
    }

    private bool IsShown(CellBox? box, int pointedID)
    {
        if (!isShown || shownID != pointedID || shownRevision != World.Revision) return false;
        if (box is CellBox cells) return shownBox is CellBox shown && shown.IsSameAs(cells);
        return shownBox == null;
    }

    private void Show(CellBox? box, int pointedID)
    {
        isShown = true;
        shownBox = box;
        shownID = pointedID;
        shownRevision = World.Revision;

        if (box is CellBox cells)
        {
            Selection.Pick(World, cells);
            preview.ShowBox(cells, false);
        }
        else
        {
            Selection.Pick(World, pointedID);
            preview.HideBox();
        }
        Selection.FindModels(worldController.Models, false);
        preview.Highlight(Selection.Models, false);
    }
}
