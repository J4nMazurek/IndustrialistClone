using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Finds the wire under the cursor. Wires are thin and have no colliders, so it looks for the closest one on the screen.
// Part of DeleteTool.
[Serializable]
public class WirePicker
{
    [Tooltip("How close to a wire the cursor has to be to pick it, in pixels on a 1080p screen.")]
    [SerializeField, Min(0f)] private float distance = 9f;
    [Tooltip("The part at each end of a wire that can't be picked, because there you point at the building.")]
    [SerializeField, Range(0f, 0.4f)] private float endPart = 0.08f;

    private const int Pieces = 12;         // straight ones, enough to follow the curve
    private const float SagMargin = 1.7f;  // a wire that is seen at an angle can seem to hang lower than it does

    public bool TryFind(World world, out Wire found)
    {
        found = null;
        Camera view = Camera.main;
        if (view == null || Mouse.current == null) return false;

        Vector2 cursor = Mouse.current.position.ReadValue();
        float closest = ToolPointer.ToPixels(distance);
        foreach (Wire wire in world.Wires.Values)
        {
            // The x-ray view may draw it a bit to the side of its model
            WireLine line = XRayView.Strength > 0f ? wire.XRayLine : wire.Line;
            if (IsCloser(view, cursor, line, ref closest)) found = wire;
        }
        return found != null;
    }

    // Lowers closest if this wire is closer to the cursor
    private bool IsCloser(Camera view, Vector2 cursor, WireLine line, ref float closest)
    {
        // Most wires are nowhere near, and their two ends are enough to tell
        Vector2 start = view.WorldToScreenPoint(line.From);
        Vector2 end = view.WorldToScreenPoint(line.To);
        float bowPart = line.Bow.magnitude / Mathf.Max(0.1f, Wire.GetDistance(line.From, line.To));
        float mostSag = Vector2.Distance(start, end) * (GameRules.Power.WireSag + bowPart) * SagMargin;
        if (GetDistance(cursor, start, end) > closest + mostSag) return false;

        bool isCloser = false;
        Vector3 last = GetPoint(view, line, 0);
        for (int piece = 1; piece <= Pieces; piece++)
        {
            Vector3 next = GetPoint(view, line, piece);
            bool isInView = last.z > 0f && next.z > 0f;
            float pieceDistance = GetDistance(cursor, last, next);
            if (isInView && pieceDistance < closest)
            {
                closest = pieceDistance;
                isCloser = true;
            }
            last = next;
        }
        return isCloser;
    }

    // On the screen, z is the distance to the camera
    private Vector3 GetPoint(Camera view, WireLine line, int piece)
    {
        float part = Mathf.Lerp(endPart, 1f - endPart, piece / (float)Pieces);
        return view.WorldToScreenPoint(line.GetPoint(part));
    }

    // From a point to a straight line between two others
    private static float GetDistance(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 line = to - from;
        if (line.sqrMagnitude < 0.001f) return Vector2.Distance(point, from);   // too short to divide by
        float part = Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude);
        return Vector2.Distance(point, from + line * part);
    }
}
