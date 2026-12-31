using System;
using System.Collections.Generic;
using UnityEngine;

// The link between the rules (World) and what you see and hear. Sits on "World" in the Hierarchy.
// Tools change the factory only through TryPlace, Remove, TryConnect, TurnAround, PlacePipes, SetChoice and
// SwitchFixture, because those also show the change and remember it for undo.
[DefaultExecutionOrder(-10)]   // the world moves on before anything shows it
public class WorldController : MonoBehaviour
{
    [SerializeField] private BuildRegistry registry;
    [Tooltip("How many changes Ctrl+Z can take back. Counts from the next start.")]
    [SerializeField, Range(1, 1000)] private int undoSteps = 100;

    [Header("What shows the world")]
    [SerializeField] private WorldModels models;
    [SerializeField] private MachineAnimations animations;
    [SerializeField] private MachineEffects machineEffects;
    [SerializeField] private MachineOperating operating;
    [SerializeField] private PlacementEffects placementEffects;
    [SerializeField] private NoPowerSigns noPowerSigns;

    public World World { get; private set; }
    public History History { get; private set; }
    public BuildRegistry Registry => registry;
    public WorldModels Models => models;

    private float waitingTime;   // seconds the world still has to catch up with

    private void Awake()
    {
        registry.Initialize();
        World = new World();
        History = new History(undoSteps);
    }

    private void Update()
    {
        float step = GameRules.Steps.Seconds;
        waitingTime = Mathf.Min(waitingTime + Time.deltaTime, step * GameRules.Steps.MostPerFrame);
        while (waitingTime >= step)
        {
            waitingTime -= step;
            World.Tick(step);
        }
    }

    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        build = null;
        if (!World.CanPlace(definition, rotation, position)) return false;

        List<Pipe> replaced = RemovePipesUnder(definition, rotation, position);
        if (!World.TryPlace(definition, rotation, position, out build)) return false;
        build.InnerPipes?.TakeOver(replaced);

        Build placed = build;   // lambdas can't capture an out parameter
        Show(placed);
        models.RefreshPipes();
        Remember(HistoryThing.Build, 1, 0, Undo, Redo);
        if (definition.HasInnerPipes)
        {
            FitFixturesAround(new[] { position });
            World.TryGetBuild(position, out build);   // it may be another version by now
            models.RefreshPipes();
        }
        return true;

        // What is in the line goes back to the pipes that were there, and into the building again
        void Undo()
        {
            RemoveWithoutUndo(placed);
            placed.InnerPipes?.GiveBack(replaced);
        }

        void Redo()
        {
            placed.InnerPipes?.TakeOver(replaced);
            RestoreWithoutUndo(placed);
        }
    }

    // Only junctions and fixtures can be placed on top of pipes
    private List<Pipe> RemovePipesUnder(BuildDefinition definition, int rotation, Vector2Int position)
    {
        List<Pipe> removed = new();
        if (!definition.HasInnerPipes) return removed;

        Vector2Int size = definition.GetSize(rotation);
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
                if (World.TryGetPipe(position + new Vector2Int(x, y), out Pipe pipe)) removed.Add(pipe);
        foreach (Pipe pipe in removed) RemovePipe(pipe);
        return removed;
    }

    // Fixtures take over the highest tier of the pipes that are joined to them. In a row they pass that on.
    private void FitFixturesAround(IEnumerable<Vector2Int> changedCells)
    {
        Queue<Vector2Int> cells = new();
        foreach (Vector2Int cell in changedCells) AddWithNeighbours(cell);
        while (cells.Count > 0)
        {
            if (!World.TryGetBuild(cells.Dequeue(), out Build fixture) || fixture.Fixture == null) continue;
            BuildDefinition fitting = FixtureVersions.Fit(World, fixture);
            if (fitting == fixture.Definition) continue;

            Build version = World.CreateVersion(fixture, fitting);
            SwapWithoutUndo(fixture, version);
            Remember(HistoryThing.Build, 0, 0, () => SwapWithoutUndo(version, fixture), () => SwapWithoutUndo(fixture, version));
            AddWithNeighbours(version.Position);
        }

        void AddWithNeighbours(Vector2Int cell)
        {
            cells.Enqueue(cell);
            foreach (PipeSides side in PipeSidesExtensions.Each) cells.Enqueue(cell + side.Offset());
        }
    }

    // Removes a building with its wires, a pipe or a wire
    public bool Remove(int instanceID)
    {
        if (World.Wires.TryGetValue(instanceID, out Wire wire)) RemoveWire(wire);
        else if (World.Pipes.TryGetValue(instanceID, out Pipe pipe)) RemovePipe(pipe);
        else if (World.Builds.TryGetValue(instanceID, out Build build)) RemoveBuild(build);
        else return false;

        models.RefreshPipes();
        return true;
    }

    private void RemoveBuild(Build build)
    {
        foreach (Wire wire in build.Wires.ToArray()) RemoveWire(wire);
        RemoveWithoutUndo(build);
        Remember(HistoryThing.Build, 0, 1, () => RestoreWithoutUndo(build), () => RemoveWithoutUndo(build));
    }

    private void RemovePipe(Pipe pipe)
    {
        RemoveWithoutUndo(pipe);
        Remember(HistoryThing.Pipe, 0, 1, () => RestoreWithoutUndo(pipe), () => RemoveWithoutUndo(pipe));
    }

    private void RemoveWire(Wire wire)
    {
        RemoveWithoutUndo(wire);
        Remember(HistoryThing.Wire, 0, 1, () => RestoreWithoutUndo(wire), () => RemoveWithoutUndo(wire));
    }

    // Power goes from the first one to the second
    public bool TryConnect(WireEnd from, WireEnd to, out Wire wire)
    {
        if (!World.TryConnect(from, to, out Wire added))
        {
            wire = null;
            return false;
        }

        wire = added;   // lambdas can't capture an out parameter
        Show(added);
        Remember(HistoryThing.Wire, 1, 0, () => RemoveWithoutUndo(added), () => RestoreWithoutUndo(added));
        return true;
    }

    // The same between two whole buildings, with a wire for every color that both have
    public bool TryConnect(Build from, Build to)
    {
        List<(WireEnd from, WireEnd to)> added = new();
        if (WireRules.Check(WirePick.AllOf(from), WirePick.AllOf(to), added, new()) != WireProblem.None) return false;

        bool hasAdded = false;
        foreach ((WireEnd start, WireEnd end) in added) hasAdded |= TryConnect(start, end, out _);
        return hasAdded;
    }

    // False if power can only go the way it does now
    public bool TurnAround(Wire wire)
    {
        if (!WireRules.CanSend(wire.ToNode, wire.FromNode)) return false;
        TurnWithoutUndo(wire);
        Remember(HistoryThing.Wire, 0, 0, () => TurnWithoutUndo(wire), () => TurnWithoutUndo(wire));
        return true;
    }

    // Opens or closes a valve, or whatever the handle of a fixture does
    public bool SwitchFixture(Build build)
    {
        if (build.Fixture == null || !build.Fixture.CanSwitch) return false;
        int old = build.Fixture.Setting;
        int next = (old + 1) % build.Fixture.SettingCount;
        SetFixtureWithoutUndo(build, next);
        Remember(HistoryThing.Setting, 0, 0, () => SetFixtureWithoutUndo(build, old), () => SetFixtureWithoutUndo(build, next));
        return true;
    }

    // Places a line of pipes that PipePlanner worked out
    public void PlacePipes(Dictionary<Vector2Int, PlannedPipe> plan)
    {
        PipeChange change = new(this, plan);
        World.PlacePipes(plan);
        change.FindPlacedPipes();
        foreach (Vector2Int cell in plan.Keys) placementEffects.PlacedPipe(cell);
        change.RefreshModels();
        Remember(HistoryThing.Pipe, change.AddedCount, 0, change.Undo, change.Redo);
        FitFixturesAround(plan.Keys);
        models.RefreshPipes();
    }

    // What the player picks for a building, like what a sorter sends straight on. Null = nothing.
    // isHot is for a dispenser, everything else takes what it gets
    public void SetChoice(Build build, ResourceDefinition choice, bool isHot = false)
    {
        ResourceDefinition old = build.Choice;
        bool wasHot = build.Task is DispenserTask { IsHot: true };
        if (choice == old && isHot == wasHot) return;
        SetChoiceWithoutUndo(build, choice, isHot);
        Remember(HistoryThing.Choice, 0, 0, () => SetChoiceWithoutUndo(build, old, wasHot), () => SetChoiceWithoutUndo(build, choice, isHot));
    }

    // After a factory is loaded: the models of everything, without sounds and dust
    public void ShowAll()
    {
        foreach (Build build in World.Builds.Values) AddModel(build);
        foreach (Wire wire in World.Wires.Values) models.Add(wire);
        foreach (Pipe pipe in World.Pipes.Values) models.MarkChanged(pipe);
        models.RefreshPipes();
    }

    // Undo and redo return what happened, for the player. Null if there was nothing to do.
    public string Undo()
    {
        string result = History.Undo();
        models.RefreshPipes();
        return result;
    }

    public string Redo()
    {
        string result = History.Redo();
        models.RefreshPipes();
        return result;
    }

    private void Remember(HistoryThing thing, int placed, int removed, Action undo, Action redo) =>
        History.Add(Time.frameCount, thing, placed, removed, undo, redo);

    // ---- The same changes without remembering them ----
    // Only for undo and redo. Anything else that uses them can't be undone.

    private void RemoveWithoutUndo(Build build)
    {
        if (!World.RemoveBuild(build.InstanceID)) return;
        Hide(build);
        placementEffects.Removed(build);
    }

    // One version of a fixture for another, without a sound or dust. What is in its pipes stays there.
    private void SwapWithoutUndo(Build old, Build version)
    {
        if (!World.RemoveBuild(old.InstanceID)) return;
        Hide(old);
        version.InnerPipes.TakeOver(old.InnerPipes.Pipes);
        World.Restore(version);
        AddModel(version);
    }

    private void RemoveWithoutUndo(Wire wire)
    {
        if (!World.RemoveWire(wire.InstanceID)) return;

        models.Remove(wire);
        placementEffects.Removed(wire);
    }

    private void TurnWithoutUndo(Wire wire)
    {
        World.TurnAround(wire);
        placementEffects.Placed(wire);
    }

    // Through the board, so logic and the signs know that it was done by hand
    private static void SetChoiceWithoutUndo(Build build, ResourceDefinition choice, bool isHot)
    {
        if (build.Board.TryGetSignal(DispenserTask.HotKey, out Signal hot)) hot.Set(isHot ? 1f : 0f, SetBy.Hand);
        if (build.Board.TryGetSignal(BuildSignals.Choice, out Signal signal)) signal.Set(choice, SetBy.Hand);
    }

    private void SetFixtureWithoutUndo(Build build, int setting)
    {
        if (build.Board.TryGetSignal(BuildSignals.Open, out Signal open)) open.Set(setting == 0 ? 1f : 0f, SetBy.Hand);
        else if (build.Board.TryGetSignal(BuildSignals.Limit, out Signal limit)) limit.Set(GameRules.Pipes.GateTemperatures[setting], SetBy.Hand);
        placementEffects.Switched();
    }

    public void RemoveWithoutUndo(Pipe pipe)
    {
        if (!World.RemovePipe(pipe.InstanceID)) return;

        models.Remove(pipe);
        placementEffects.Removed(pipe);
    }

    private void RestoreWithoutUndo(Build build)
    {
        if (World.Restore(build)) Show(build);
    }

    private void RestoreWithoutUndo(Wire wire)
    {
        if (World.Restore(wire)) Show(wire);
    }

    public void RestoreWithoutUndo(Pipe pipe)
    {
        if (!World.Restore(pipe)) return;

        models.MarkChanged(pipe);
        placementEffects.PlacedPipe(pipe.Position);
    }

    private void Show(Build build) => placementEffects.Placed(build, AddModel(build));

    private Transform AddModel(Build build)
    {
        Transform place = models.Add(build, out GameObject model);
        BuildAnimator animator = animations.Add(build, model);
        machineEffects.Add(build, model, animator);
        operating.Add(build, model);
        return place;
    }

    private void Hide(Build build)
    {
        noPowerSigns.Remove(build.InstanceID);
        machineEffects.Remove(build.InstanceID);
        operating.Remove(build.InstanceID);
        animations.Remove(build.InstanceID);
        models.Remove(build);
    }

    private void Show(Wire wire)
    {
        models.Add(wire);
        placementEffects.Placed(wire);
    }

    // For PipeChange, when a pipe stays where it is but changes
    public void ShowPipePlaced(Pipe pipe) => placementEffects.PlacedPipe(pipe.Position);
}
