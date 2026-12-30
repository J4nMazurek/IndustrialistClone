using UnityEngine;

// Something that would be placed: a building or a piece of pipe
public readonly struct Ghost
{
    public readonly GameObject Model;   // the prefab
    public readonly Pose Pose;
    public readonly Vector3 Scale;
    public readonly bool IsValid;

    public Ghost(GameObject model, Pose pose, Vector3 scale, bool isValid)
    {
        Model = model;
        Pose = pose;
        Scale = scale;
        IsValid = isValid;
    }

    public static Ghost Of(BuildDefinition definition, int rotation, Vector2Int position, bool isValid) => new(
        definition.Prefab, WorldModels.GetBuildPose(definition, rotation, position),
        definition.Prefab.transform.localScale, isValid);

    public static Ghost Of(PipePiece piece, Vector2Int cell, bool isValid) =>
        new(piece.Model, piece.GetPose(cell), piece.Scale, isValid);
}
