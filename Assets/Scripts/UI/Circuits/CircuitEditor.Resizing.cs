using UnityEngine;

// Making a part bigger or smaller: one that is selected on its own has handles on its corners and sides.
public partial class CircuitEditor
{
    private const float MostInside = 0.25f;     // the part of its size where the handles are, so there is room left to move it
    private const float CornerPart = 0.3f;      // of a side that belongs to the corner

    private RectInt areaBefore;
    private Vector2Int sizeBefore, grabbed;     // the handle, like PointedHandle

    // How far beside an edge the player still has it, in units. The canvas knows how big that is on screen.
    public float HandleReach { get; set; } = 0.35f;

    // The handle under the mouse: -1 is left or below, 1 right or above, and zero none
    public Vector2Int PointedHandle { get; private set; }

    public CircuitPart Resizable
    {
        get
        {
            if (Selection.Count != 1 || Held != null || WireStart != null) return null;
            foreach (int id in Selection)
                if (Design.Find(id) is { IsChip: false } part && GateTypes.TryFind(part.Type, out GateType type) && type.CanResize()) return part;
            return null;
        }
    }

    private Vector2Int FindHandle(Vector2 place)
    {
        if (Resizable is not { } part) return Vector2Int.zero;
        RectInt area = PartShape.Of(part, Design).GetArea(part.Position);
        Vector2 inside = Vector2.Min((Vector2)area.size * MostInside, Vector2.one * HandleReach);
        bool isInside = new Rect(area.position, area.size).Contains(place);
        if (!isInside && PointedPart != 0 && PointedPart != part.Id) return Vector2Int.zero;   // its neighbour goes first
        int x = GetSide(place.x, area.xMin, area.xMax, inside.x), y = GetSide(place.y, area.yMin, area.yMax, inside.y);
        if (x == 0 && y == 0 || Mathf.Abs(x) > 1 || Mathf.Abs(y) > 1) return Vector2Int.zero;
        if (x == 0) x = GetSide(place.x, area.xMin, area.xMax, Mathf.Min(1f, area.width * CornerPart));
        if (y == 0) y = GetSide(place.y, area.yMin, area.yMax, Mathf.Min(1f, area.height * CornerPart));
        return new Vector2Int(x, y);
    }

    // -1 and 1 at the edges, 0 in between and 2 too far away
    private int GetSide(float place, float low, float high, float inside) =>
        place < low - HandleReach || place > high + HandleReach ? 2 : place < low + inside ? -1 : place > high - inside ? 1 : 0;

    private void StartResize()
    {
        CircuitPart part = Resizable;
        Dragging = Drag.Resize;
        MoveFits = true;
        sizeBefore = part.Size;
        areaBefore = PartShape.Of(part, Design).GetArea(part.Position);
    }

    // The other side stays where it is
    private void ResizePart()
    {
        CircuitPart part = Resizable;
        GateTypes.TryFind(part.Type, out GateType type);
        Vector2Int wanted = areaBefore.size + Vector2Int.RoundToInt(Pointer - DragStart) * grabbed;
        wanted = Vector2Int.Max(wanted, Vector2Int.one);
        if (type.KeepsShape)
        {
            // It follows the side that is pulled the furthest
            float wide = wanted.x / (float)areaBefore.width, high = wanted.y / (float)areaBefore.height;
            bool followsHeight = grabbed.x == 0 || grabbed.y != 0 && Mathf.Abs(high - 1f) > Mathf.Abs(wide - 1f);
            if (followsHeight) wanted.x = Mathf.Max(1, Mathf.RoundToInt(areaBefore.width * high));
        }
        part.Size = wanted;
        part.Size = PartSize.Clean(part, Design);
        Vector2Int size = PartShape.Of(part, Design).Size;
        part.Position = new Vector2Int(grabbed.x < 0 ? areaBefore.xMax - size.x : areaBefore.x, grabbed.y < 0 ? areaBefore.yMax - size.y : areaBefore.y);
        MoveFits = FitsHere(part);
    }

    private bool FitsHere(CircuitPart part) => Design.IsFree(PartShape.Of(part, Design).GetArea(part.Position), part.Type == PanelTypes.Cover, other => other == part);

    private void PutSizeBack()
    {
        if (Resizable is { } part) (part.Size, part.Position) = (sizeBefore, areaBefore.position);
    }

    private void EndResize()
    {
        CircuitPart part = Resizable;
        if (part.Size == sizeBefore && part.Position == areaBefore.position) return;
        if (MoveFits)
        {
            Commit();
            Tell();
            return;
        }
        PutSizeBack();
        Refused?.Invoke("There is no room for that");
    }

    // Of the part that is selected
    public void UseUsualSize()
    {
        if (Resizable is not { } part) return;
        Flush();
        sizeBefore = part.Size;
        areaBefore = PartShape.Of(part, Design).GetArea(part.Position);
        part.Size = Vector2Int.zero;
        MoveFits = FitsHere(part);
        EndResize();
    }
}
