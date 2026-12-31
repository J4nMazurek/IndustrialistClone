using System;
using UnityEngine;

// The shape of a hanging wire. It hangs through, and it bows a bit to the side where the wires of a pole would otherwise
// lie on top of each other, because its nodes are in line with them.
public readonly struct WireLine : IEquatable<WireLine>
{
    // A wire never hangs lower than this part of the height of its lowest end
    private const float LowestPart = 0.5f;

    public readonly Vector3 From, To;
    public readonly Vector3 Bow;   // how far its middle is to the side

    public WireLine(Vector3 from, Vector3 to, Vector3 bow = default)
    {
        From = from;
        To = to;
        Bow = bow;
    }

    public static WireLine Between(WireEnd from, WireEnd to) => Between(from, to, false);

    // Where the x-ray view draws it
    public static WireLine BetweenMarkers(WireEnd from, WireEnd to) => Between(from, to, true);

    private static WireLine Between(WireEnd from, WireEnd to, bool isXRay)
    {
        Vector3 start = GetPosition(from.Build, from.Point, isXRay);
        Vector3 end = GetPosition(to.Build, to.Point, isXRay);
        Vector3 side = Vector3.Cross(Vector3.up, end - start).normalized;
        (int place, int count, float spacing) atFrom = FindPlace(from, side, isXRay);
        (int place, int count, float spacing) atTo = FindPlace(to, side, isXRay);

        // The end with the most nodes tells the wires apart. With equal ones the choice may not depend on the direction.
        bool usesFrom = atFrom.count != atTo.count ? atFrom.count > atTo.count : IsFirst(from.Build.Position, to.Build.Position);
        (int place, int count, _) = usesFrom ? atFrom : atTo;

        float inMiddle = (atFrom.spacing + atTo.spacing) * 0.5f;
        float missing = Mathf.Max(0f, GameRules.Power.WireGap - Mathf.Abs(inMiddle)) * (inMiddle < 0f ? -1f : 1f);
        return new WireLine(start, end, side * ((place - (count - 1) * 0.5f) * missing));
    }

    private static Vector3 GetPosition(Build build, int point, bool isXRay) =>
        isXRay ? build.GetWireMarker(point) : build.GetWirePoint(point);

    // Which one it is of the points with its voltage, how many there are, and how far apart they are seen along the wire
    private static (int place, int count, float spacing) FindPlace(WireEnd end, Vector3 side, bool isXRay)
    {
        WirePoint[] points = end.Build.Definition.Power.Points;
        int place = 0, count = 0, first = 0, last = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i].Voltage != end.Voltage) continue;
            if (i == end.Point) place = count;
            if (count == 0) first = i;
            last = i;
            count++;
        }
        if (count < 2) return (place, count, 0f);
        Vector3 row = GetPosition(end.Build, last, isXRay) - GetPosition(end.Build, first, isXRay);
        return (place, count, Vector3.Dot(row, side) / (count - 1));
    }

    private static bool IsFirst(Vector2Int a, Vector2Int b) => a.x != b.x ? a.x < b.x : a.y < b.y;

    public WireLine MovedBy(Vector3 offset) => new(From + offset, To + offset, Bow);

    // t goes from 0 to 1
    public Vector3 GetPoint(float t)
    {
        float sag = Mathf.Min(Vector3.Distance(From, To) * GameRules.Power.WireSag, Mathf.Min(From.y, To.y) * LowestPart);
        return Vector3.Lerp(From, To, t) + (Bow + Vector3.down * sag) * (4f * t * (1f - t));
    }

    public bool Equals(WireLine other) => From == other.From && To == other.To && Bow == other.Bow;
    public override bool Equals(object other) => other is WireLine line && Equals(line);
    public override int GetHashCode() => HashCode.Combine(From, To, Bow);
}
