using System.Collections.Generic;
using UnityEngine;

// The factory without anything to look at: what stands where and what is joined to what. Change it through
// WorldController, which also shows the change and remembers it for undo.
// Buildings, pipes and wires share one row of instance IDs. Buildings and pipes also share the grid.
public class World
{
    public SparseInfiniteGrid<int> Cells { get; } = new(0);   // the instance ID in every cell, 0 = empty
    public Dictionary<int, Build> Builds { get; } = new();
    public Dictionary<int, Pipe> Pipes { get; } = new();
    public Dictionary<int, Wire> Wires { get; } = new();
    public Weather Weather { get; } = new();                  // and the time of day
    public Wallet Wallet { get; } = new(GameRules.Money.Start);
    public bool IsSandbox => Wallet.IsFree;                   // the mode of this factory, from the pause menu: Normal or Sandbox
    public Air Air { get; } = new();
    public DataWires Data { get; } = new();                   // the cables of logic

    // Goes up whenever something is placed, removed, joined or wired, so others know when to look again
    public int Revision { get; private set; }

    public int NextInstanceID { get; set; } = 1;   // 0 means empty. Only for WorldSave.

    private readonly PipeNetworks networks;
    private readonly Electricity electricity;
    private int innerPipesCount;      // junctions and fixtures. Without any, pipes don't have to look for them

    public World()
    {
        networks = new PipeNetworks(this);
        electricity = new Electricity(this);
    }

    // One step: hands out power, runs the machines and moves resources through the pipes
    public void Tick(float deltaTime)
    {
        Weather.Tick(deltaTime);
        electricity.Tick(deltaTime);
        Data.Tick();
        foreach (Build build in Builds.Values) build.Tick(deltaTime, Weather);
        Air.Tick(deltaTime);
        networks.Tick(deltaTime);
    }

    public bool IsFree(Vector2Int cell) => Cells[cell.x, cell.y] == 0;

    public bool TryGetBuild(Vector2Int cell, out Build build) =>
        Builds.TryGetValue(Cells[cell.x, cell.y], out build);

    public bool TryGetPipe(Vector2Int cell, out Pipe pipe) =>
        Pipes.TryGetValue(Cells[cell.x, cell.y], out pipe);

    // The pipe that is reached by going into a cell in this direction. Also finds the ones inside a junction or fixture.
    public bool TryGetPipe(Vector2Int cell, PipeSides direction, out Pipe pipe)
    {
        if (TryGetPipe(cell, out pipe)) return true;
        return TryGetBuild(cell, out Build build) && build.InnerPipes != null &&
            build.InnerPipes.TryGetPipe(cell, direction.Opposite(), out pipe);
    }

    // ---- Buildings ----

    // A junction or fixture also fits on top of pipes. WorldController takes those away first.
    public bool CanPlace(BuildDefinition definition, int rotation, Vector2Int position)
    {
        InnerPipes innerPipes = null;
        Vector2Int size = definition.GetSize(rotation);
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
            {
                Vector2Int cell = position + new Vector2Int(x, y);
                if (IsFree(cell)) continue;
                if (!definition.HasInnerPipes || !TryGetPipe(cell, out Pipe pipe)) return false;
                innerPipes ??= Build.NotInWorld(definition, position, rotation).InnerPipes;
                if (!innerPipes.CanReplace(this, pipe)) return false;
            }

        return true;
    }

    // Whether it fits here once this building is gone
    public bool CanReplace(Build old, BuildDefinition definition, Vector2Int position)
    {
        Vector2Int size = definition.GetSize(old.Rotation);
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
            {
                Vector2Int cell = position + new Vector2Int(x, y);
                if (!IsFree(cell) && !(TryGetBuild(cell, out Build build) && build == old)) return false;
            }
        return true;
    }

    // So every pipe knows its network, also right after a change
    public void RefreshNetworks() => networks.Refresh();

    private bool IsFree(Vector2Int position, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
            for (int y = 0; y < size.y; y++)
                if (!IsFree(position + new Vector2Int(x, y))) return false;

        return true;
    }

    // Only on free ground
    public bool TryPlace(BuildDefinition definition, int rotation, Vector2Int position, out Build build)
    {
        build = null;
        if (!IsFree(position, definition.GetSize(rotation))) return false;

        build = new Build(NextInstanceID++, definition, position, rotation);
        Add(build);
        return true;
    }

    // Puts back something that was removed, with everything that was in it. False if the place is taken by now.
    public bool Restore(Build build)
    {
        if (Builds.ContainsKey(build.InstanceID)) return false;
        if (!IsFree(build.Position, build.Size)) return false;

        Add(build);
        return true;
    }

    public bool RemoveBuild(int instanceID)
    {
        if (!Builds.Remove(instanceID, out Build build)) return false;
        if (build.InnerPipes != null) innerPipesCount--;

        while (build.Wires.Count > 0) RemoveWire(build.Wires[0].InstanceID);
        while (build.DataWires.Count > 0) RemoveDataWire(build.DataWires[0].InstanceID);
        SetCells(build, 0);
        PipesChanged();
        return true;
    }

    private void Add(Build build)
    {
        Builds.Add(build.InstanceID, build);
        build.World = this;
        build.Task?.Enter(this);
        if (build.InnerPipes != null) innerPipesCount++;
        SetCells(build, build.InstanceID);
        electricity.MarkOutdated();
        PipesChanged();
    }

    private void SetCells(Build build, int value)
    {
        for (int x = 0; x < build.Size.x; x++)
            for (int y = 0; y < build.Size.y; y++)
                Cells[build.Position.x + x, build.Position.y + y] = value;
    }

    // The same fixture for another pipe, with the same settings. It isn't in the world yet, Restore puts it there.
    public Build CreateVersion(Build fixture, BuildDefinition version)
    {
        Build build = new(NextInstanceID++, version, fixture.Position, fixture.Rotation);
        bool isSameKind = version.Fixture.Pipe.Kind == fixture.Definition.Fixture.Pipe.Kind;
        if (isSameKind) build.Choice = fixture.Choice;
        build.Fixture.Setting = fixture.Fixture.Setting;
        return build;
    }

    // The knob or handle of a fixture. False if it has none, or if it's in that position already.
    public bool SetFixture(Build build, int setting)
    {
        if (build.Fixture == null || build.Fixture.Setting == setting || setting >= build.Fixture.SettingCount) return false;
        build.Fixture.Setting = setting;
        PipesChanged();
        return true;
    }

    // Null = nothing. The x-ray view shows it, so that has to know about it.
    public void SetChoice(Build build, ResourceDefinition choice)
    {
        build.Choice = choice;
        Revision++;
    }

    // What a machine can't use anymore goes back into the pipe at that port. Only where there is more of the same already:
    // in any other line it would be in the way.
    public void GiveBack(Build build, int node, Stock from, ResourceDefinition resource)
    {
        Vector2Int cell = build.GetPipeCell(node);
        if (!TryGetPipe(cell, build.GetNodeCell(node).Towards(cell), out Pipe pipe) || pipe.Network == null) return;
        if (!pipe.Network.Contents.Exists(other => other.Resource == resource && other.Amount > 0)) return;
        NodeState moved = new();
        from.MoveTo(moved, resource, pipe.Network.GetRoom(resource));
        pipe.Network.Receive(resource, moved.Amount, moved.Temperature);
    }

    // ---- Pipes ----

    // Applies a plan from PipePlanner
    public void PlacePipes(Dictionary<Vector2Int, PlannedPipe> plan)
    {
        foreach ((Vector2Int cell, PlannedPipe planned) in plan)
        {
            if (!TryGetPipe(cell, out Pipe pipe))
            {
                pipe = new Pipe(NextInstanceID++, planned.Definition, cell);
                Add(pipe);
            }
            pipe.Definition = planned.Definition;
            pipe.Connections = planned.Connections;
        }
        PipesChanged();
    }

    // Changes a pipe that is there already. The pipes it is joined to have to be changed along with it.
    public void SetPipe(Pipe pipe, PlannedPipe state)
    {
        pipe.Definition = state.Definition;
        pipe.Connections = state.Connections;
        PipesChanged();
    }

    // It still knows its old network, so it gets back its share of what was inside
    public bool Restore(Pipe pipe)
    {
        if (!IsFree(pipe.Position)) return false;

        Add(pipe);
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (TryGetJoined(pipe, side, out Pipe next)) next.Connections |= side.Opposite();
        PipesChanged();
        return true;
    }

    public bool RemovePipe(int instanceID)
    {
        if (!Pipes.Remove(instanceID, out Pipe pipe)) return false;

        Cells[pipe.Position.x, pipe.Position.y] = 0;
        foreach (PipeSides side in PipeSidesExtensions.Each)
            if (TryGetJoined(pipe, side, out Pipe next)) next.Connections &= ~side.Opposite();
        PipesChanged();
        return true;
    }

    // All of them, also the ones inside junctions and fixtures
    public IEnumerable<Pipe> GetAllPipes()
    {
        foreach (Pipe pipe in Pipes.Values) yield return pipe;
        foreach (Build build in Builds.Values)
        {
            if (build.InnerPipes == null) continue;
            foreach (Pipe pipe in build.InnerPipes.Pipes) yield return pipe;
        }
    }

    // A valve gets other pipes when it opens or closes
    public bool Contains(Pipe pipe)
    {
        if (!pipe.IsInBuild) return Pipes.ContainsKey(pipe.InstanceID);
        if (!Builds.TryGetValue(pipe.InstanceID, out Build build)) return false;
        foreach (Pipe own in build.InnerPipes.Pipes)
            if (own == pipe) return true;
        return false;
    }

    // The pipe that shares its contents with this one on that side, if there is one. Goes in and out of junctions and fixtures.
    public bool TryGetNext(Pipe pipe, PipeSides side, out Pipe next)
    {
        next = null;
        bool isJoined = pipe.Connections.Has(side);
        if (!isJoined && (innerPipesCount == 0 || pipe.IsInBuild)) return false;
        if (!TryGetPipe(pipe.Position + side.Offset(), side, out next) || next.Kind != pipe.Kind) return false;
        return isJoined || next.IsInBuild;   // a pipe in front of a junction or fixture is joined to it
    }

    // Only between normal pipes, because the ones in a building don't remember what they are joined to
    public bool TryGetJoined(Pipe pipe, PipeSides side, out Pipe next)
    {
        next = null;
        return pipe.Connections.Has(side) && TryGetPipe(pipe.Position + side.Offset(), out next);
    }

    private void Add(Pipe pipe)
    {
        Pipes.Add(pipe.InstanceID, pipe);
        Cells[pipe.Position.x, pipe.Position.y] = pipe.InstanceID;
    }

    // Also after a change to the buildings, because their ports belong to the networks
    private void PipesChanged()
    {
        networks.MarkOutdated();
        Revision++;
    }

    // ---- Wires ----

    // Power goes from the first one to the second
    public bool TryConnect(WireEnd from, WireEnd to, out Wire wire)
    {
        wire = null;
        if (!WireRules.CanSend(from.Node, to.Node)) return false;
        if (WireRules.Check(from, to) != WireProblem.None) return false;

        wire = new Wire(NextInstanceID++, from, to);
        Add(wire);
        return true;
    }

    // False if power can only go the way it does now
    public bool TurnAround(Wire wire)
    {
        if (!WireRules.CanSend(wire.ToNode, wire.FromNode)) return false;
        wire.TurnAround();
        WiresChanged();
        return true;
    }

    // Both of its buildings have to be there
    public bool Restore(Wire wire)
    {
        if (!Builds.ContainsKey(wire.From.InstanceID) || !Builds.ContainsKey(wire.To.InstanceID)) return false;
        if (Wires.ContainsKey(wire.InstanceID)) return false;

        wire.Flow = 0f;
        Add(wire);
        return true;
    }

    public bool RemoveWire(int instanceID)
    {
        if (!Wires.Remove(instanceID, out Wire wire)) return false;

        wire.From.Wires.Remove(wire);
        wire.To.Wires.Remove(wire);
        wire.FromNode.Wires.Remove(wire);
        wire.ToNode.Wires.Remove(wire);
        WiresChanged();
        return true;
    }

    private void Add(Wire wire)
    {
        Wires.Add(wire.InstanceID, wire);
        wire.From.Wires.Add(wire);
        wire.To.Wires.Add(wire);
        wire.FromNode.Wires.Add(wire);
        wire.ToNode.Wires.Add(wire);
        WiresChanged();
    }

    private void WiresChanged()
    {
        electricity.MarkOutdated();
        Revision++;
    }

    // ---- Data cables ----

    public bool TryConnect(DataEnd from, DataEnd to, out DataWire wire)
    {
        wire = null;
        if (DataWires.Check(from, to) != DataProblem.None) return false;

        wire = new DataWire(NextInstanceID++, from, to);
        return Restore(wire);
    }

    // Both of its buildings have to be there, with signals that still exist
    public bool Restore(DataWire wire)
    {
        if (!Builds.ContainsKey(wire.From.Build.InstanceID) || !Builds.ContainsKey(wire.To.Build.InstanceID)) return false;
        if (Data.All.ContainsKey(wire.InstanceID) || DataWires.Check(wire.From, wire.To) != DataProblem.None) return false;
        Data.Add(wire);
        Revision++;
        return true;
    }

    public bool RemoveDataWire(int instanceID)
    {
        if (!Data.All.TryGetValue(instanceID, out DataWire wire)) return false;
        Data.Remove(wire);
        Revision++;
        return true;
    }

    // From a building to another version of it. The old one is gone from the world by now, the new one is there.
    public void MoveDataWires(Build old, List<DataWire> wires, Build version)
    {
        foreach (DataWire wire in wires)
        {
            (float before, float last)? state = wire.To.Build == old ? wire.Target.LogicState : null;
            wire.Replace(old, version);
            if (!Restore(wire)) continue;
            if (state != null && wire.To.Build == version) wire.Target.RestoreLogic(state.Value);
        }
    }
}
