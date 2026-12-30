using UnityEngine;

// Which model a pipe cell shows and how it is turned. PipeDefinition.GetPiece picks it.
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

    public Pose GetPose(Vector2Int cell) => new(GridMath.GetCenter(cell), GridMath.GetTurn(Rotation));

    public bool Same(PipePiece other) =>
        Model == other.Model && Rotation == other.Rotation && Mirrored == other.Mirrored;
}
