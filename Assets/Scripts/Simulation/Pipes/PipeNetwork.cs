using System.Collections.Generic;
using UnityEngine;

// All pipes that are joined together. They share their contents, so whatever goes in on one side is
// available everywhere. PipeNetworks makes new ones when something is placed or removed.
public class PipeNetwork
{
    private class Port
    {
        public Build Build;
        public int Node;
        public float Allowance;   // how much may pass right now, builds up with the speed of the pipes
    }

    public ResourceKind Kind { get; }
    public List<Pipe> Pipes { get; } = new();
    public List<NodeState> Contents { get; } = new();   // one for every resource that is in it
    public int Capacity { get; private set; }
    public float Speed { get; private set; } = float.MaxValue;   // per second and port. The slowest pipe decides.
    public bool HasSources => sources.Count > 0;
    public bool HasTargets => targets.Count > 0;

    // Everything machines ever put in and took out, so the x-ray view can see how much is on its way
    public long PutIn { get; private set; }
    public long TakenOut { get; private set; }

    // Every machine port on it
    public IEnumerable<(Build build, int node)> Ports
    {
        get
        {
            foreach (Port port in sources) yield return (port.Build, port.Node);
            foreach (Port port in targets) yield return (port.Build, port.Node);
        }
    }

    private readonly List<Port> sources = new();   // machine outputs
    private readonly List<Port> targets = new();   // machine inputs
    private int pipesLeft;   // how many pipes still have their share of the contents in here, see TakeOver
    private int turn;        // who goes first, so every machine gets a share when there isn't enough

    public PipeNetwork(ResourceKind kind) => Kind = kind;

    public int Amount
    {
        get
        {
            int amount = 0;
            foreach (NodeState content in Contents) amount += content.Amount;
            return amount;
        }
    }

    public void Add(Pipe pipe)
    {
        Pipes.Add(pipe);
        pipesLeft++;
        Capacity += pipe.Definition.Capacity;
        Speed = Mathf.Min(Speed, pipe.Definition.Speed);
    }

    public void AddPort(Build build, int node)
    {
        bool isSource = build.Definition.Nodes[node].Direction == NodeDirection.Output;
        List<Port> ports = isSource ? sources : targets;
        ports.Add(new Port { Build = build, Node = node });
    }

    // Moves the share of an older network that this many of its pipes held to this one. What is left stays with the other
    // pipes, so nothing gets lost or doubled. It can be more than fits, and then nothing new comes in for a while.
    public void TakeOver(PipeNetwork old, int pipeCount)
    {
        if (old.pipesLeft <= 0) return;
        pipeCount = Mathf.Min(pipeCount, old.pipesLeft);
        foreach (NodeState content in old.Contents)
        {
            if (content.Amount <= 0) continue;
            int share = (int)((long)content.Amount * pipeCount / old.pipesLeft);
            Put(content.Resource, share, content.Temperature);
            content.Remove(share);
        }
        old.pipesLeft -= pipeCount;
    }

    // How much more of something fits in. Fluids don't mix.
    public int GetRoom(ResourceDefinition resource) => CanTake(resource) ? Mathf.Max(0, Capacity - Amount) : 0;

    // For the outputs of a fixture. Machines wait until Collect fetches it.
    public void Receive(ResourceDefinition resource, int amount, float temperature)
    {
        Put(resource, amount, temperature);
        PutIn += amount;
    }

    public void Tick(float deltaTime)
    {
        turn++;

        // Out before in, so everything spends at least one step in the pipes and loses some heat there
        Deliver(deltaTime);
        Contents.RemoveAll(content => content.Amount <= 0);

        // What machines give back goes first. Otherwise fresh water from a pump could fill up a loop
        // until the machine in it has no room left to empty itself.
        Collect(deltaTime, false);
        Collect(deltaTime, true);

        if (Kind != ResourceKind.Fluid) return;
        int amount = Amount;
        foreach (NodeState content in Contents)
            content.Temperature = Heat.CoolInPipes(content.Temperature, deltaTime, Pipes.Count, amount);
    }

    private void Deliver(float deltaTime)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            Port port = targets[(i + turn) % targets.Count];
            int allowed = GetAllowance(port, deltaTime);

            // Every time another resource goes first, or a fixture would only ever let the first one through
            for (int j = 0; j < Contents.Count && allowed > 0; j++)
            {
                NodeState content = Contents[(j + turn / targets.Count) % Contents.Count];
                if (content.Amount <= 0) continue;
                int given = port.Build.Insert(port.Node, content.Resource,
                    Mathf.Min(allowed, content.Amount), content.Temperature);
                content.Remove(given);
                port.Allowance -= given;
                allowed -= given;
                TakenOut += given;
            }
        }
    }

    private void Collect(float deltaTime, bool fromGround)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            Port port = sources[(i + turn) % sources.Count];
            if (port.Build.TakesFromGround != fromGround) continue;

            int allowed = Mathf.Min(GetAllowance(port, deltaTime), Capacity - Amount);
            ResourceDefinition waiting = port.Build.Nodes[port.Node].Resource;
            if (allowed <= 0 || waiting == null || !CanTake(waiting)) continue;

            int taken = port.Build.Extract(port.Node, allowed, out ResourceDefinition resource, out float temperature);
            Put(resource, taken, temperature);
            port.Allowance -= taken;
            PutIn += taken;
        }
    }

    private int GetAllowance(Port port, float deltaTime)
    {
        // Doesn't save up more than one unit on top, or a port would let a burst through after a pause
        port.Allowance = Mathf.Min(port.Allowance, 1f) + Speed * deltaTime;
        return Mathf.FloorToInt(port.Allowance);
    }

    // Items can travel together, fluids can't
    private bool CanTake(ResourceDefinition resource)
    {
        if (Kind == ResourceKind.Item) return true;
        foreach (NodeState content in Contents)
            if (content.Amount > 0 && content.Resource != resource) return false;
        return true;
    }

    private void Put(ResourceDefinition resource, int amount, float temperature)
    {
        if (amount <= 0) return;

        NodeState content = null;
        foreach (NodeState existing in Contents)
            if (existing.Resource == resource) content = existing;
        if (content == null) Contents.Add(content = new NodeState());
        content.Add(resource, amount, temperature);
    }
}
