using System.Collections.Generic;
using UnityEngine;

// What a click would copy, move or delete: one thing, or everything in a box.
public class WorldSelection
{
    public List<Build> Builds { get; } = new();
    public List<Pipe> Pipes { get; } = new();
    public List<Wire> Wires { get; } = new();
    public HashSet<int> IDs { get; } = new();           // of all of them
    public List<GameObject> Models { get; } = new();    // filled in by FindModels

    public bool IsEmpty => IDs.Count == 0;

    public void Clear()
    {
        Builds.Clear();
        Pipes.Clear();
        Wires.Clear();
        IDs.Clear();
        Models.Clear();
    }

    // Replaces the selection with one thing. An ID of 0 leaves it empty.
    public void Pick(World world, int instanceID)
    {
        Clear();
        if (world.Builds.TryGetValue(instanceID, out Build build)) Builds.Add(build);
        else if (world.Pipes.TryGetValue(instanceID, out Pipe pipe)) Pipes.Add(pipe);
        else if (world.Wires.TryGetValue(instanceID, out Wire wire)) Wires.Add(wire);
        else return;
        IDs.Add(instanceID);
    }

    // Replaces the selection with all buildings and pipes that touch the box
    public void Pick(World world, CellBox box)
    {
        Clear();
        box.Collect(world, Builds, Pipes);
        foreach (Build build in Builds) IDs.Add(build.InstanceID);
        foreach (Pipe pipe in Pipes) IDs.Add(pipe.InstanceID);
    }

    public void Add(Wire wire)
    {
        Wires.Add(wire);
        IDs.Add(wire.InstanceID);
    }

    // The models to highlight. When deleting, the wires of a building go with it.
    public void FindModels(WorldModels models, bool withWiresOfBuilds)
    {
        Models.Clear();
        foreach (Build build in Builds)
        {
            AddModel(models, build.InstanceID);
            if (!withWiresOfBuilds) continue;
            foreach (Wire wire in build.Wires) AddModel(models, wire.InstanceID);
        }
        foreach (Pipe pipe in Pipes) AddModel(models, pipe.InstanceID);
        foreach (Wire wire in Wires) AddModel(models, wire.InstanceID);
    }

    private void AddModel(WorldModels models, int instanceID)
    {
        if (models.TryGetModel(instanceID, out GameObject model)) Models.Add(model);
    }
}
