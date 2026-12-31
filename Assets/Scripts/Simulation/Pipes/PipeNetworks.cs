using System.Collections.Generic;
using UnityEngine;

// Groups all pipes that are joined into networks, and does that again after something changed.
// Belongs to a World.
public class PipeNetworks
{
    private readonly World world;
    private readonly List<PipeNetwork> networks = new();
    private readonly List<PortLink> links = new();   // ports that touch, without a pipe
    private bool isOutdated;

    // Only used while rebuilding
    private readonly HashSet<Pipe> grouped = new();
    private readonly List<Pipe> open = new();
    private readonly Dictionary<PipeNetwork, int> oldNetworks = new();   // and how many of their pipes are in the new one

    public PipeNetworks(World world) => this.world = world;

    // Call it after a change to pipes or buildings. The next step rebuilds everything at once.
    public void MarkOutdated() => isOutdated = true;

    // Normally the next step does it
    public void Refresh()
    {
        if (isOutdated) Rebuild();
    }

    public void Tick(float deltaTime)
    {
        Refresh();
        foreach (PipeNetwork network in networks) network.Tick(deltaTime);
        foreach (PortLink link in links) link.Tick();
    }

    private void Rebuild()
    {
        isOutdated = false;
        networks.Clear();
        links.Clear();

        foreach (Pipe pipe in world.GetAllPipes())
            if (grouped.Add(pipe)) networks.Add(CreateNetwork(pipe));
        foreach (Build build in world.Builds.Values)
        {
            AddPorts(build);
            AddLinks(build);
        }

        grouped.Clear();
        oldNetworks.Clear();
    }

    // A network with everything that is joined to this pipe. What was inside stays with the pipes it was in,
    // so cutting a line splits its contents, and removing a pipe loses what that piece held.
    private PipeNetwork CreateNetwork(Pipe first)
    {
        PipeNetwork network = new(first.Kind);
        oldNetworks.Clear();
        open.Add(first);

        while (open.Count > 0)
        {
            Pipe pipe = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);

            if (pipe.Network != null)
                oldNetworks[pipe.Network] = oldNetworks.GetValueOrDefault(pipe.Network) + 1;
            pipe.Network = network;
            network.Add(pipe);

            foreach (PipeSides side in PipeSidesExtensions.Each)
                if (world.TryGetNext(pipe, side, out Pipe next) && grouped.Add(next))
                    open.Add(next);
        }

        foreach ((PipeNetwork old, int pipeCount) in oldNetworks) network.TakeOver(old, pipeCount);
        return network;
    }

    // Joins the ports of a building to the pipes in front of them
    private void AddPorts(Build build)
    {
        for (int i = 0; i < build.Nodes.Length; i++)
        {
            NodeDefinition node = build.Definition.Nodes[i];
            if (node.Direction == NodeDirection.Through) continue;   // a junction is part of the network itself

            // The pipe in front of it, but a fixture stands at the end of its own pipes
            Vector2Int cell = build.GetPipeCell(i);
            PipeSides direction = build.GetNodeCell(i).Towards(cell);
            if (build.Fixture != null)
            {
                build.Fixture.GetEnd(i).Network.AddPort(build, i);
                continue;
            }
            if (world.TryGetPipe(cell, direction, out Pipe pipe) && pipe.Kind == node.Kind) pipe.Network.AddPort(build, i);
        }
    }

    // Joins outputs to inputs that they touch. Only from the outputs, so every pair is found once.
    private void AddLinks(Build build)
    {
        if (build.InnerPipes != null) return;
        for (int i = 0; i < build.Nodes.Length; i++)
        {
            NodeDefinition node = build.Definition.Nodes[i];
            if (node.Direction != NodeDirection.Output) continue;

            if (world.TryGetTouchingPort(node, build.GetNodeCell(i), build.GetPipeCell(i), out Build other, out int input))
                links.Add(new PortLink(build, i, other, input));
        }
    }
}
