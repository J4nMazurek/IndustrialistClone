using System;
using System.Collections.Generic;
using UnityEngine;

public class WorldController : MonoBehaviour
{
    public World world;
    public BuildRegistry buildRegistry;
    public History History { get; } = new();   // for undo

    private const float TickTime = 0.1f;   // seconds between two steps of the machines and pipes
    private const int MaxTicks = 5;        // per frame, so a hitch doesn't cause the next one
    private float tickTimer;

    private readonly Dictionary<int, GameObject> models = new();
    private readonly Dictionary<Transform, int> modelIDs = new();   // model root to instance ID
    private readonly Dictionary<int, PipePiece> pipePieces = new();   // what each pipe currently shows
    private readonly HashSet<Vector2Int> changedPipes = new();        // cells that may need another model
    private readonly Dictionary<int, BuildAnimator> animators = new();
    private readonly DarkMaterials darkMaterials = new();
    private NoPowerSigns noPowerSigns;
    private BuildEffects machineEffects;   // smoke, sparks and light
    private Daylight daylight;
    public PlacementEffects Effects { get; private set; }   // sounds and dust

    private void Awake()
    {
        buildRegistry.Initialize();
        world = new World();
        noPowerSigns = new NoPowerSigns(buildRegistry.NoPowerSign);
        machineEffects = new BuildEffects(buildRegistry.SmokeMaterial, buildRegistry.SparkMaterial);
        Effects = new PlacementEffects(buildRegistry, transform);
        daylight = new Daylight(buildRegistry.Daylight, world.Weather);
    }

    private void Update()
    {
        tickTimer = Mathf.Min(tickTimer + Time.deltaTime, TickTime * MaxTicks);
        for (; tickTimer >= TickTime; tickTimer -= TickTime) world.Tick(TickTime);
        noPowerSigns.Update(world, models);
        foreach (BuildAnimator animator in animators.Values) animator.Update(Time.deltaTime, world.Weather);
    }

    private void LateUpdate()
    {
        Effects.Update(Time.deltaTime);
        Camera camera = Camera.main;
        if (camera == null) return;
        daylight.Update(camera, world, models);
        machineEffects.Update(Time.deltaTime, camera, CameraController.IsTopDown, world.Weather.Wind);
    }

    private void OnDestroy()
    {
        foreach (BuildAnimator animator in animators.Values) animator.Destroy();
        darkMaterials.Destroy();
        machineEffects?.Destroy();
        Effects?.Destroy();
        daylight?.Destroy();
    }

    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        if (!world.CanPlace(definition, rotation, position))
            return false;
        return true;
    }

    // Every change below goes into the history. Take and Put are the same changes without that.
    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        if (!world.TryPlace(definition, rotation, position, out build))
            return false;

        SpawnModel(build);
        UpdatePipesAround(build);
        Build placed = build;
        Record(HistoryThing.Build, 1, 0, () => Take(placed), () => Put(placed));
        return true;
    }

    // Removes a building with its wires, a pipe or a wire
    public bool Remove(int instanceID)
    {
        if (world.Wires.TryGetValue(instanceID, out Wire wire))
        {
            Take(wire);
            Record(HistoryThing.Wire, 0, 1, () => Put(wire), () => Take(wire));
        }
        else if (world.Pipes.TryGetValue(instanceID, out Pipe pipe))
        {
            Take(pipe);
            Record(HistoryThing.Pipe, 0, 1, () => Put(pipe), () => Take(pipe));
        }
        else if (world.BuildInstances.TryGetValue(instanceID, out Build build))
        {
            foreach (Wire attached in build.Wires.ToArray()) Remove(attached.InstanceID);
            Take(build);
            Record(HistoryThing.Build, 0, 1, () => Put(build), () => Take(build));
        }
        else return false;

        UpdateChangedPipes();
        return true;
    }

    // Hangs a wire between two buildings
    public bool TryConnect(Build a, Build b)
    {
        if (!world.TryConnect(a, b, out Wire wire)) return false;
        SpawnModel(wire);
        Record(HistoryThing.Wire, 1, 0, () => Take(wire), () => Put(wire));
        return true;
    }

    // Both return what happened, for the player. Null if there was nothing to do.
    public string Undo()
    {
        string result = History.Undo();
        UpdateChangedPipes();
        return result;
    }

    public string Redo()
    {
        string result = History.Redo();
        UpdateChangedPipes();
        return result;
    }

    private void Record(HistoryThing thing, int placed, int removed, Action undo, Action redo) =>
        History.Add(Time.frameCount, thing, placed, removed, undo, redo);

    private void Take(Build build)
    {
        if (!world.Remove(build.InstanceID)) return;
        noPowerSigns.Remove(build.InstanceID);
        machineEffects.Remove(build.InstanceID);
        if (animators.Remove(build.InstanceID, out BuildAnimator animator)) animator.Destroy();
        DestroyModel(build.InstanceID);
        Effects.Removed(build);
        MarkPipesAround(build);
    }

    private void Take(Pipe pipe)
    {
        if (!world.RemovePipe(pipe.InstanceID)) return;
        pipePieces.Remove(pipe.InstanceID);
        DestroyModel(pipe.InstanceID);
        Effects.Removed(pipe);
        MarkPipesAround(pipe);
    }

    private void Take(Wire wire)
    {
        if (!world.RemoveWire(wire.InstanceID) || !models.Remove(wire.InstanceID, out GameObject model)) return;
        WireModels.Destroy(model);
        Effects.Removed(wire);
    }

    private void Put(Build build)
    {
        if (!world.Restore(build)) return;
        SpawnModel(build);
        MarkPipesAround(build);
    }

    private void Put(Pipe pipe)
    {
        if (!world.Restore(pipe)) return;
        Effects.PlacedPipes();
        changedPipes.Add(pipe.Position);
        MarkPipesAround(pipe);
    }

    private void Put(Wire wire)
    {
        if (world.Restore(wire)) SpawnModel(wire);
    }

    public bool TryGetModel(int instanceID, out GameObject model) => models.TryGetValue(instanceID, out model);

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
        // What was in each cell, without a definition if there was no pipe yet
        List<(Vector2Int cell, PlannedPipe before)> old = new();
        foreach (Vector2Int cell in plan.Keys)
            old.Add((cell, world.TryGetPipe(cell, out Pipe pipe)
                ? new PlannedPipe(pipe.Definition, pipe.Connections) : default));

        world.PlacePipes(plan);
        Effects.PlacedPipes();

        List<(Pipe pipe, PlannedPipe before, PlannedPipe after)> changes = new();
        int added = 0;
        foreach ((Vector2Int cell, PlannedPipe before) in old)
        {
            world.TryGetPipe(cell, out Pipe pipe);
            changes.Add((pipe, before, plan[cell]));
            if (before.Definition == null) added++;
            MarkPipesAround(pipe);   // they may have to close an end against a thinner pipe
            changedPipes.Add(cell);
        }
        UpdateChangedPipes();
        Record(HistoryThing.Pipe, added, 0, () => TakeBack(changes), () => PlaceAgain(changes));
    }

    private void TakeBack(List<(Pipe pipe, PlannedPipe before, PlannedPipe after)> changes)
    {
        if (!changes.Exists(change => change.before.Definition == null)) Effects.PlacedPipes();   // only an upgrade
        foreach ((Pipe pipe, PlannedPipe before, _) in changes)
        {
            if (before.Definition == null) Take(pipe);
            else world.SetPipe(pipe, before);
            MarkPipesAround(pipe);
            changedPipes.Add(pipe.Position);
        }
    }

    private void PlaceAgain(List<(Pipe pipe, PlannedPipe before, PlannedPipe after)> changes)
    {
        Effects.PlacedPipes();
        foreach ((Pipe pipe, PlannedPipe before, _) in changes)
            if (before.Definition == null) Put(pipe);
        foreach ((Pipe pipe, _, PlannedPipe after) in changes)
        {
            world.SetPipe(pipe, after);
            MarkPipesAround(pipe);
            changedPipes.Add(pipe.Position);
        }
    }

    // Pipes put a port plate where a machine's port faces them
    private void UpdatePipesAround(Build build)
    {
        MarkPipesAround(build);
        UpdateChangedPipes();
    }

    private void MarkPipesAround(Build build)
    {
        for (int i = 0; i < build.Nodes.Length; i++) changedPipes.Add(build.GetPipeCell(i));
    }

    private void MarkPipesAround(Pipe pipe)
    {
        foreach (PipeSides side in PipeSidesExtensions.Each) changedPipes.Add(pipe.Position + side.Offset());
    }

    // At the end of a step, so a pipe doesn't get a new model for every neighbour that changes
    private void UpdateChangedPipes()
    {
        foreach (Vector2Int cell in changedPipes) UpdatePipeModel(cell);
        changedPipes.Clear();
    }

    // Swaps the model if the connections or the tier of this cell now need another one
    private void UpdatePipeModel(Vector2Int cell)
    {
        if (!world.TryGetPipe(cell, out Pipe pipe)) return;

        PipePiece piece = pipe.Definition.GetPiece(pipe.Connections, world.GetPortSides(cell, pipe.Kind),
            world.GetThinnerSides(cell, pipe.Definition, pipe.Connections));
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

    private void DestroyModel(int instanceID)
    {
        if (!models.Remove(instanceID, out GameObject model)) return;
        modelIDs.Remove(model.transform);
        Destroy(model);
    }

    private void SpawnModel(Wire wire)
    {
        models.Add(wire.InstanceID, WireModels.Create(wire, buildRegistry.WireMaterial));
        Effects.Placed(wire);
    }

    private void SpawnModel(Build build)
    {
        Pose pose = GetBuildPose(build.Definition, build.Rotation, build.Position);
        // The animations also set the position of the model itself, so its place on the grid is on a parent
        GameObject model = new(build.Definition.name);
        model.transform.SetPositionAndRotation(pose.position, pose.rotation);
        GameObject moving = Instantiate(build.Definition.Prefab, model.transform);
        moving.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        models.Add(build.InstanceID, model);
        modelIDs.Add(model.transform, build.InstanceID);

        BuildAnimator animator = BuildAnimator.Create(build, moving, darkMaterials);
        if (animator != null) animators.Add(build.InstanceID, animator);
        machineEffects.Add(build, moving, animator);
        Effects.Placed(build, model.transform);
    }
}