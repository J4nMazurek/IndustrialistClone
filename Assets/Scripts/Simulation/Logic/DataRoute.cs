using System;
using UnityEngine;

// Where a data cable lies: along the grid with one corner, on the ground. Cables from the same building lie next to
// each other, by the place of their signal in its list.
public readonly struct DataRoute : IEquatable<DataRoute>
{
    private const int Lanes = 5;
    private const float LaneWidth = 0.17f;   // metres

    public readonly Vector2 From, Corner, To;   // x is world X, y is world Z

    private DataRoute(Vector2 from, Vector2 to)
    {
        From = from;
        To = to;
        Corner = new Vector2(to.x, from.y);
    }

    public static DataRoute Of(DataWire wire) => new(GetPoint(wire.From, wire.Source), GetPoint(wire.To, wire.Target));

    // While it hangs on the cursor
    public static DataRoute Between(DataEnd from, Vector3 to) =>
        new(GetPoint(from, from.TryGetSignal(out Signal signal) ? signal : null), new Vector2(to.x, to.z));

    public static DataRoute Between(DataEnd from, Build to) => Between(from, GridMath.GetCenter(to.Position, to.Size));

    private static Vector2 GetPoint(DataEnd end, Signal signal)
    {
        Vector3 center = GridMath.GetCenter(end.Build.Position, end.Build.Size);
        int index = 0;
        foreach (Signal other in end.Build.Board.Signals)
        {
            if (other == signal) break;
            index++;
        }
        float lane = (index % Lanes - Lanes / 2) * LaneWidth;
        return new Vector2(center.x + lane, center.z + lane);
    }

    public bool Equals(DataRoute other) => From == other.From && To == other.To;
}
