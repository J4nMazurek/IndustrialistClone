using System.Collections.Generic;
using UnityEngine;

// The way a wire runs: only straight and with right angles, from an output to an input. Where the player put no corners
// it finds one by itself. The editor and the board in the world both draw this.
public static class CircuitRoute
{
    private const int Lead = 1;    // units straight out of a pin before the first bend

    public static bool TryFill(CircuitDesign design, CircuitWire wire, List<Vector2Int> points)
    {
        points.Clear();
        if (!TryGetPin(design, wire.From, wire.FromPin, false, out Vector2Int from, out int lane) ||
            !TryGetPin(design, wire.To, wire.ToPin, true, out Vector2Int to, out _)) return false;
        Fill(from, to, wire.Corners, lane, points);
        return true;
    }

    public static bool TryGetPin(CircuitDesign design, int part, string key, bool isInput, out Vector2Int place, out int lane)
    {
        place = default;
        lane = 0;
        CircuitPart found = design.Find(part);
        if (found == null) return false;
        PartShape shape = PartShape.Of(found, design);
        CircuitPin[] pins = isInput ? shape.Inputs : shape.Outputs;
        for (int i = 0; i < pins.Length; i++)
        {
            if (pins[i].Key != key) continue;
            place = found.Position + pins[i].Offset;
            lane = i;
            return true;
        }
        return false;
    }

    // lane is the number of the output, so the wires of a row of pins don't run on top of each other
    public static void Fill(Vector2Int from, Vector2Int to, List<Vector2Int> corners, int lane, List<Vector2Int> points)
    {
        points.Clear();
        points.Add(from);
        if (corners.Count > 0)
        {
            foreach (Vector2Int corner in corners)
            {
                Add(points, new Vector2Int(corner.x, points[^1].y));
                Add(points, corner);
            }
            // On to the pin first and then up or down, or it would run back over itself
            if (points[^1].y != to.y) Add(points, new Vector2Int(to.x - Lead, points[^1].y));
            Add(points, new Vector2Int(points[^1].x, to.y));
        }
        else if (from.y == to.y && to.x >= from.x) { }
        else if (to.x >= from.x + 2 * Lead)
        {
            // Going up, the highest pin bends first, and going down the lowest, so they don't cross each other
            int room = to.x - from.x - 2 * Lead;
            int bend = from.x + Lead + Mathf.Min(to.y > from.y ? lane : Gate.BusBits - 1 - lane, room);
            Add(points, new Vector2Int(bend, from.y));
            Add(points, new Vector2Int(bend, to.y));
        }
        else
        {
            // Back to the left: around, halfway between the two
            int middle = from.y == to.y ? from.y - 4 - lane : (from.y + to.y) / 2;
            Add(points, new Vector2Int(from.x + Lead + lane, from.y));
            Add(points, new Vector2Int(from.x + Lead + lane, middle));
            Add(points, new Vector2Int(to.x - Lead, middle));
            Add(points, new Vector2Int(to.x - Lead, to.y));
        }
        Add(points, to);
    }

    private static void Add(List<Vector2Int> points, Vector2Int point)
    {
        if (points[^1] != point) points.Add(point);
    }

    public static float GetDistance(List<Vector2Int> points, Vector2 place)
    {
        float least = float.MaxValue;
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 low = Vector2Int.Min(points[i - 1], points[i]), high = Vector2Int.Max(points[i - 1], points[i]);
            Vector2 closest = new(Mathf.Clamp(place.x, low.x, high.x), Mathf.Clamp(place.y, low.y, high.y));
            least = Mathf.Min(least, Vector2.Distance(place, closest));
        }
        return least;
    }
}
