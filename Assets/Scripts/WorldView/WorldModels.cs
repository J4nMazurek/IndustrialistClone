using System.Collections.Generic;
using UnityEngine;

// The 3D models of everything that is placed. Sits on "Models" in the Hierarchy, and all models hang below it.
// WorldController tells it what was placed or removed.
public class WorldModels : MonoBehaviour
{
    [SerializeField] private WorldController worldController;

    [Header("Wires, radius in metres")]
    [SerializeField] private Material wireMaterial;
    [SerializeField, Min(0.005f)] private float normalRadius = 0.06f;
    [SerializeField, Min(0.005f)] private float highVoltageRadius = 0.09f;

    [Header("Data cables, metres")]
    [SerializeField, Min(0.01f)] private float cableWidth = 0.07f;
    [SerializeField, Min(0.005f)] private float cableHeight = 0.035f;

    private readonly Dictionary<int, GameObject> models = new();    // by instance ID
    private readonly Dictionary<Transform, int> instanceIDs = new(); 
    private readonly Dictionary<int, PipePiece> pipePieces = new();    // what each pipe shows now
    private readonly HashSet<Vector2Int> changedPipes = new();         // cells that may need another pipe model

    private World World => worldController.World;

    public bool TryGetModel(int instanceID, out GameObject model) => models.TryGetValue(instanceID, out model);

    // What a ray hit. Falls back to the grid cell when it slips past the colliders.
    public bool TryGetInstance(RaycastHit hit, out int instanceID)
    {
        for (Transform part = hit.transform; part != null; part = part.parent)
            if (instanceIDs.TryGetValue(part, out instanceID)) return true;

        Vector2Int cell = GridMath.GetCell(hit.point);
        instanceID = World.Cells[cell.x, cell.y];
        return models.ContainsKey(instanceID);
    }

    public float GetWireRadius(Voltage voltage) => voltage == Voltage.High ? highVoltageRadius : normalRadius;

    // Where a building's model stands. Placed models and the preview both use it.
    public static Pose GetBuildPose(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Vector3 middle = GridMath.GetCenter(position, definition.GetSize(rotation));
        // Models from Blender often have a rotation of their own
        return new Pose(middle, GridMath.GetTurn(rotation) * definition.Prefab.transform.rotation);
    }

    // Returns the object that holds its place on the grid. The model hangs below it, because the animations
    // also set the position of the model itself.
    public Transform Add(Build build, out GameObject model)
    {
        Pose pose = GetBuildPose(build.Definition, build.Rotation, build.Position);
        Transform place = CreatePlace(build.InstanceID, build.Definition.name, pose);

        model = Instantiate(build.Definition.Prefab, place);
        model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        MarkPipesAround(build);
        return place;
    }

    public void Remove(Build build)
    {
        DestroyModel(build.InstanceID);
        MarkPipesAround(build);
    }

    private Transform CreatePlace(int instanceID, string title, Pose pose)
    {
        GameObject place = new(title);
        place.transform.SetParent(transform, false);
        place.transform.SetPositionAndRotation(pose.position, pose.rotation);
        models.Add(instanceID, place);
        instanceIDs.Add(place.transform, instanceID);
        return place.transform;
    }

    private void DestroyModel(int instanceID)
    {
        if (!models.Remove(instanceID, out GameObject model)) return;
        instanceIDs.Remove(model.transform);
        Destroy(model);
    }

    // They have no colliders, so they never block the player or a click
    public void Add(Wire wire)
    {
        Mesh mesh = new();
        WireMesh.Fill(mesh, new[] { wire.Line }, GetWireRadius(wire.Voltage));
        AddMesh(wire.InstanceID, "Wire", mesh);
    }

    public void Add(DataWire wire) =>
        AddMesh(wire.InstanceID, "Data cable", CableMesh.Create(DataRoute.Of(wire), cableWidth, cableHeight));

    private void AddMesh(int instanceID, string title, Mesh mesh)
    {
        GameObject model = new(title);
        model.transform.SetParent(transform, false);
        model.AddComponent<MeshFilter>().sharedMesh = mesh;
        model.AddComponent<MeshRenderer>().sharedMaterial = wireMaterial;
        models.Add(instanceID, model);
    }

    public void Remove(Wire wire) => RemoveMesh(wire.InstanceID);
    public void Remove(DataWire wire) => RemoveMesh(wire.InstanceID);

    private void RemoveMesh(int instanceID)
    {
        if (!models.Remove(instanceID, out GameObject model)) return;
        Destroy(model.GetComponent<MeshFilter>().sharedMesh);   // Unity doesn't free it by itself
        Destroy(model);
    }

    // A pipe's model depends on what is around it, so a change marks cells and RefreshPipes updates them once

    // Its neighbours may have to close an end against it, or open one
    public void MarkChanged(Pipe pipe)
    {
        changedPipes.Add(pipe.Position);
        foreach (PipeSides side in PipeSidesExtensions.Each) changedPipes.Add(pipe.Position + side.Offset());
    }

    // Pipes put a port plate where a machine's port faces them, and fixtures cover the ends that nothing faces
    private void MarkPipesAround(Build build)
    {
        if (build.Fixture != null) changedPipes.Add(build.Position);
        for (int i = 0; i < build.Nodes.Length; i++) changedPipes.Add(build.GetPipeCell(i));
    }

    public void Remove(Pipe pipe)
    {
        pipePieces.Remove(pipe.InstanceID);
        DestroyModel(pipe.InstanceID);
        MarkChanged(pipe);
    }

    public void RefreshPipes()
    {
        foreach (Vector2Int cell in changedPipes)
        {
            if (World.TryGetPipe(cell, out Pipe pipe)) RefreshPipe(pipe);
            else if (World.TryGetBuild(cell, out Build build) && build.Fixture != null) RefreshCaps(build);
        }
        changedPipes.Clear();
    }

    private void RefreshCaps(Build fixture)
    {
        if (!models.TryGetValue(fixture.InstanceID, out GameObject place)) return;
        FixtureCaps.Show(place.transform,
            FixtureVersions.GetOpenPorts(World, fixture.Definition, fixture.Rotation, fixture.Position));
    }

    private void RefreshPipe(Pipe pipe)
    {
        PipePiece piece = World.GetPiece(pipe.Position, pipe.Definition, pipe.Connections);
        if (pipePieces.TryGetValue(pipe.InstanceID, out PipePiece shown) && shown.Same(piece)) return;

        pipePieces[pipe.InstanceID] = piece;
        ShowPiece(pipe, piece);
    }

    private void ShowPiece(Pipe pipe, PipePiece piece)
    {
        Transform place = GetPipePlace(pipe);
        place.name = pipe.Definition.DisplayName;
        foreach (Transform old in place) Destroy(old.gameObject);

        Pose pose = piece.GetPose(pipe.Position);
        GameObject model = Instantiate(piece.Model, pose.position, pose.rotation, place);
        model.transform.localScale = piece.Scale;
    }

    // The place keeps its collider while the model in it changes
    private Transform GetPipePlace(Pipe pipe)
    {
        if (models.TryGetValue(pipe.InstanceID, out GameObject existing)) return existing.transform;

        Pose pose = new(GridMath.GetCenter(pipe.Position), Quaternion.identity);
        Transform place = CreatePlace(pipe.InstanceID, pipe.Definition.DisplayName, pose);
        BoxCollider box = place.gameObject.AddComponent<BoxCollider>();
        box.center = Vector3.up * 0.5f;
        box.size = Vector3.one;
        return place;
    }
}
