using UnityEngine;

// Something that would be placed: a building or a piece of pipe
public readonly struct Ghost
{
    public readonly GameObject Model;   // the prefab
    public readonly Pose Pose;
    public readonly Vector3 Scale;
    public readonly bool IsValid;
    public readonly int? OpenPorts;     // of a pipe fixture, for its caps

    public Ghost(GameObject model, Pose pose, Vector3 scale, bool isValid, int? openPorts = null)
    {
        Model = model;
        Pose = pose;
        Scale = scale;
        IsValid = isValid;
        OpenPorts = openPorts;
    }

    // The same with only its open ends covered, if it is a pipe fixture. The plan is for what is placed with it.
    public Ghost WithCaps(World world, BuildDefinition definition, int rotation, Vector2Int position, FixturePlan plan) =>
        definition.IsFixture
            ? new Ghost(Model, Pose, Scale, IsValid, FixtureVersions.GetOpenPorts(world, definition, rotation, position, plan))
            : this;

    public static Ghost Of(BuildDefinition definition, int rotation, Vector2Int position, bool isValid) => new(
        definition.Prefab, WorldModels.GetBuildPose(definition, rotation, position),
        definition.Prefab.transform.localScale, isValid);

    public static Ghost Of(PipePiece piece, Vector2Int cell, bool isValid) =>
        new(piece.Model, piece.GetPose(cell), piece.Scale, isValid);
}
