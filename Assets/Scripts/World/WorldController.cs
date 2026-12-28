using System.Collections.Generic;
using UnityEngine;

public class WorldController : MonoBehaviour
{
    public World world;
    public BuildRegistry buildRegistry;

    private const float TickTime = 0.1f;   // seconds between two steps of the machines and pipes
    private const int MaxTicks = 5;        // per frame, so a hitch doesn't cause the next one
    private float tickTimer;

    private readonly Dictionary<int, GameObject> models = new();
    private readonly Dictionary<Transform, int> modelIDs = new();   // model root to instance ID
    private readonly Dictionary<int, PipePiece> pipePieces = new();   // what each pipe currently shows

    private void Awake()
    {
        buildRegistry.Initialize();
        world = new World();
    }

    private void Update()
    {
        tickTimer = Mathf.Min(tickTimer + Time.deltaTime, TickTime * MaxTicks);
        for (; tickTimer >= TickTime; tickTimer -= TickTime) world.Tick(TickTime);
    }

    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        if (!world.CanPlace(definition, rotation, position))
            return false;
        return true;
    }

    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        if (!world.TryPlace(definition, rotation, position, out build))
            return false;

        SpawnModel(build);
        UpdatePipesAround(build);
        return true;
    }

    public bool Remove(int instanceID)
    {
        world.BuildInstances.TryGetValue(instanceID, out Build build);
        world.Pipes.TryGetValue(instanceID, out Pipe pipe);

        if (!world.Remove(instanceID) && !world.RemovePipe(instanceID))
            return false;

        if (build != null) UpdatePipesAround(build);
        if (pipe != null)
        {
            pipePieces.Remove(instanceID);
            foreach (PipeSides side in PipeSidesExtensions.Each)
                UpdatePipeModel(pipe.Position + side.Offset());
        }

        if (models.Remove(instanceID, out GameObject model))
        {
            modelIDs.Remove(model.transform);
            Destroy(model);
        }

        return true;
    }

    // Finds the build a raycast hit. Falls back to the grid cell when the ray slips past the colliders.
    public bool TryGetBuild(RaycastHit hit, out int instanceID, out GameObject model)
    {
        instanceID = 0;

        for (Transform t = hit.transform; t != null; t = t.parent)
            if (modelIDs.TryGetValue(t, out instanceID))
                break;

        if (instanceID == 0)
            instanceID = world.Buildings[Mathf.FloorToInt(hit.point.x), Mathf.FloorToInt(hit.point.z)];

        return models.TryGetValue(instanceID, out model);
    }

    // World position and rotation of a build's model. Shared by placed models and the preview ghost.
    public Pose GetBuildPose(BuildDefinition definition, int rotation, Vector2Int position)
    {
        Vector2Int size = definition.GetSize(rotation);
        Vector3 center = new Vector3(position.x + size.x * 0.5f, 0f, position.y + size.y * 0.5f);

        // Keeps the prefab's own rotation, which Blender models often have
        Quaternion rot = Quaternion.Euler(0f, rotation * 90f, 0f) * definition.Prefab.transform.rotation;
        return new Pose(center, rot);
    }

    // Places a line that World.PlanPipes accepted
    public void PlacePipes(Dictionary<Vector2Int, PlannedPipe> plan)
    {
        world.PlacePipes(plan);
        foreach (Vector2Int cell in plan.Keys)
            UpdatePipeModel(cell);
    }

    // Pipes put a port plate where a machine's port faces them
    private void UpdatePipesAround(Build build)
    {
        for (int i = 0; i < build.Nodes.Length; i++)
            UpdatePipeModel(build.GetPipeCell(i));
    }

    // Swaps the model if the connections or the tier of this cell now need another one
    private void UpdatePipeModel(Vector2Int cell)
    {
        if (!world.TryGetPipe(cell, out Pipe pipe)) return;

        PipePiece piece = pipe.Definition.GetPiece(pipe.Connections, world.GetPortSides(cell, pipe.Kind));
        if (pipePieces.TryGetValue(pipe.InstanceID, out PipePiece shown) && shown.Same(piece)) return;
        pipePieces[pipe.InstanceID] = piece;

        if (!models.TryGetValue(pipe.InstanceID, out GameObject root))
        {
            root = new GameObject();
            root.transform.position = piece.GetPose(cell).position;
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.5f, 0f);
            box.size = Vector3.one;
            models.Add(pipe.InstanceID, root);
            modelIDs.Add(root.transform, pipe.InstanceID);
        }

        root.name = pipe.Definition.DisplayName;
        foreach (Transform old in root.transform) Destroy(old.gameObject);
        Pose pose = piece.GetPose(cell);
        GameObject model = Instantiate(piece.Model, pose.position, pose.rotation, root.transform);
        model.transform.localScale = piece.Scale;
    }

    private void SpawnModel(Build build)
    {
        Pose pose = GetBuildPose(build.Definition, build.Rotation, build.Position);
        GameObject model = Instantiate(build.Definition.Prefab, pose.position, pose.rotation);
        models.Add(build.InstanceID, model);
        modelIDs.Add(model.transform, build.InstanceID);
    }
}