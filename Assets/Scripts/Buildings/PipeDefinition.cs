using System;
using UnityEngine;

// The sides of a grid cell, clockwise from above. North is +Z, east is +X.
[Flags]
public enum PipeSides : byte { None = 0, North = 1, East = 2, South = 4, West = 8, All = 15 }

public static class PipeSidesExtensions
{
    public static readonly PipeSides[] Each =
        { PipeSides.North, PipeSides.East, PipeSides.South, PipeSides.West };

    // Quarter turns clockwise, the same direction buildings rotate in
    public static PipeSides Rotate(this PipeSides sides, int turns) =>
        (PipeSides)((((int)sides << turns) | ((int)sides >> (4 - turns))) & 15);

    public static PipeSides Opposite(this PipeSides sides) => sides.Rotate(2);

    public static bool Has(this PipeSides sides, PipeSides side) => (sides & side) != 0;

    public static int Count(this PipeSides sides)
    {
        int count = 0;
        foreach (PipeSides side in Each)
            if (sides.Has(side)) count++;
        return count;
    }

    // Only for a single side
    public static Vector2Int Offset(this PipeSides side) => side switch
    {
        PipeSides.North => Vector2Int.up,
        PipeSides.East => Vector2Int.right,
        PipeSides.South => Vector2Int.down,
        PipeSides.West => Vector2Int.left,
        _ => Vector2Int.zero
    };

    // None if the cells aren't direct neighbours
    public static PipeSides Towards(this Vector2Int from, Vector2Int to)
    {
        foreach (PipeSides side in Each)
            if (from + side.Offset() == to) return side;
        return PipeSides.None;
    }
}

// Which model a pipe cell shows and how it is turned
public readonly struct PipePiece
{
    public readonly GameObject Model;
    public readonly int Rotation;     // quarter turns
    public readonly bool Mirrored;

    public PipePiece(GameObject model, int rotation, bool mirrored)
    {
        Model = model;
        Rotation = rotation;
        Mirrored = mirrored;
    }

    public Vector3 Scale => new(Mirrored ? -1f : 1f, 1f, 1f);

    public Pose GetPose(Vector2Int cell) => new(
        new Vector3(cell.x + 0.5f, 0f, cell.y + 0.5f), Quaternion.Euler(0f, Rotation * 90f, 0f));

    public bool Same(PipePiece other) =>
        Model == other.Model && Rotation == other.Rotation && Mirrored == other.Mirrored;
}

[CreateAssetMenu(
    fileName = "NewPipeDefinition",
    menuName = "Definitions/Pipe"
)]
public class PipeDefinition : ScriptableObject
{
    // The same shape with different ends: open metal joins another pipe, a port is the yellow plate
    [Serializable]
    public struct Shape
    {
        public GameObject Mid;         // all sides open
        public GameObject PortMetal;   // port on the north side, the rest open
        public GameObject PortPort;    // all sides are ports
    }

    public string Key;
    public string DisplayName;
    public ResourceKind Kind;
    public int Tier = 1;
    [Tooltip("How much one cell can hold.")]
    [Min(1)] public int Capacity = 4;
    [Tooltip("How much can pass through per second.")]
    [Min(0.1f)] public float Speed = 3f;

    [Header("Open sides of the unrotated models")]
    [Tooltip("North and south")] public Shape Straight;
    [Tooltip("North and west")] public Shape Turn;
    [Tooltip("North, east and west")] public Shape Tee;
    [Tooltip("All four sides")] public Shape Junction;

    // connections: sides joined to another pipe. ports: sides with a machine's port in front of them.
    // thinner: joined sides where the other pipe is thinner. An open end would leave a hole there.
    public PipePiece GetPiece(PipeSides connections, PipeSides ports, PipeSides thinner)
    {
        ports |= thinner;
        PipeSides sides = connections | ports;

        // A pipe always has at least two ends. Loose ones get a port plate.
        if (sides == PipeSides.None) ports = PipeSides.East | PipeSides.West;
        else if (sides.Count() == 1) ports |= sides.Opposite();
        sides = connections | ports;

        Shape shape;
        PipeSides open;
        switch (sides.Count())
        {
            case 2 when sides == sides.Opposite():
                shape = Straight; open = PipeSides.North | PipeSides.South; break;
            case 2:
                shape = Turn; open = PipeSides.North | PipeSides.West; break;
            case 3:
                shape = Tee; open = PipeSides.North | PipeSides.East | PipeSides.West; break;
            default:
                shape = Junction; open = PipeSides.All; break;
        }

        PipePiece best = default;
        int bestCost = int.MaxValue;
        Try(shape.PortMetal, PipeSides.North);
        Try(shape.Mid, PipeSides.None);
        Try(shape.PortPort, open);
        return best;

        void Try(GameObject model, PipeSides modelPorts)
        {
            for (int i = 0; i < 8; i++)
            {
                bool mirrored = i >= 4;
                int rotation = i % 4;
                if (Turned(open) != sides) continue;

                // Not every mix of ports exists as a model. A plate against another pipe looks
                // worse than an open end against a machine, so it costs more. A hole is the worst.
                PipeSides plates = Turned(modelPorts);
                int cost = (plates & ~ports).Count() * 2 + (ports & ~plates).Count() + (thinner & ~plates).Count() * 10;
                if (cost >= bestCost) continue;

                bestCost = cost;
                best = new PipePiece(model, rotation, mirrored);

                PipeSides Turned(PipeSides s) => (mirrored ? Mirror(s) : s).Rotate(rotation);
            }
        }
    }

    private static PipeSides Mirror(PipeSides sides)
    {
        PipeSides result = sides & (PipeSides.North | PipeSides.South);
        if (sides.Has(PipeSides.East)) result |= PipeSides.West;
        if (sides.Has(PipeSides.West)) result |= PipeSides.East;
        return result;
    }
}
