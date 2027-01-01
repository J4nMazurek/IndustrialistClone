using UnityEngine;

// The size that the player gives to a part that is looked at or worked by hand, on a board or a control panel. What a type
// can be is in its LeastSize, MostSize and KeepsShape.
public static class PartSize
{
    public static bool CanResize(this GateType type) => type.MostSize != Vector2Int.zero;

    // The closest size that is possible. Also for what comes from a text of somebody else, so anything can go in.
    public static Vector2Int Fit(GateType type, Vector2Int usual, Vector2Int wanted)
    {
        if (!type.CanResize() || wanted == Vector2Int.zero) return usual;
        if (!type.KeepsShape) return Vector2Int.Max(type.LeastSize, Vector2Int.Min(wanted, type.MostSize));
        Vector2Int step = GetStep(usual);
        int least = Mathf.Max(1, type.LeastSize.x / step.x), most = type.MostSize.x / step.x;
        return step * Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(wanted.x, 0, type.MostSize.x) / (float)step.x), least, most);
    }

    // The smallest whole one with the same shape: a lever of 2 x 4 grows by 1 x 2
    public static Vector2Int GetStep(Vector2Int usual)
    {
        int a = usual.x, b = usual.y;
        while (b > 0) (a, b) = (b, a % b);
        return usual / Mathf.Max(a, 1);
    }

    // The size to keep with the part: zero for the usual one, so that can change later
    public static Vector2Int Clean(CircuitPart part, CircuitDesign design)
    {
        if (part.Size == Vector2Int.zero || part.IsChip) return Vector2Int.zero;
        Vector2Int size = PartShape.Of(part, design).Size;
        return size == GetUsual(part, design) ? Vector2Int.zero : size;
    }

    public static Vector2Int GetUsual(CircuitPart part, CircuitDesign design)
    {
        CircuitPart usual = part.Clone();
        usual.Size = Vector2Int.zero;
        return PartShape.Of(usual, design).Size;
    }
}
