using System.Collections.Generic;

// Groups all pipes that are joined into networks, and does that again after something changed.
// Belongs to a World.
public class PipeNetworks
{
    private readonly World world;
    private readonly List<PipeNetwork> networks = new();
    private bool isOutdated;

    // Only used while rebuilding
    private readonly HashSet<Pipe> grouped = new();
    private readonly List<Pipe> open = new();
    private readonly Dictionary<PipeNetwork, int> oldNetworks = new();   // and how many of their pipes are in the new one

    public PipeNetworks(World world) => this.world = world;

    // Call it after a change to pipes or buildings. The next step rebuilds everything at once.
    public void MarkOutdated() => isOutdated = true;

    public void Tick(float deltaTime)
    {
        if (isOutdated) Rebuild();
        foreach (PipeNetwork network in networks) network.Tick(deltaTime);
    }

    private void Rebuild()
    {
        isOutdated = false;
        networks.Clear();

        foreach (Pipe pipe in world.Pipes.Values)
            if (grouped.Add(pipe)) networks.Add(CreateNetwork(pipe));
        foreach (Build build in world.Builds.Values) AddPorts(build);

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
                if (world.TryGetJoined(pipe, side, out Pipe next) && next.Kind == pipe.Kind && grouped.Add(next))
                    open.Add(next);
        }

        foreach ((PipeNetwork old, int pipeCount) in oldNetworks) network.TakeOver(old, pipeCount);
        return network;
    }

    // Joins the ports of a building to the pipes in front of them
    private void AddPorts(Build build)
    {
        for (int i = 0; i < build.Nodes.Length; i++)
            if (world.TryGetPipe(build.GetPipeCell(i), out Pipe pipe) && pipe.Kind == build.Definition.Nodes[i].Kind)
                pipe.Network.AddPort(build, i);
    }
}
