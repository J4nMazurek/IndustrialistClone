using System;
using System.Collections.Generic;
using UnityEngine;

// All pipes that are joined together. They share their contents, so whatever goes in on one side is
// available everywhere. World rebuilds the networks when something is placed or removed.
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
    public float Speed { get; private set; } = float.MaxValue;   // per port. The slowest pipe decides.

    // Everything machines ever put in and took out, for PipeContents to see how much is on its way
    public long PutIn { get; private set; }
    public long TakenOut { get; private set; }
    public bool HasSources => sources.Count > 0;
    public bool HasTargets => targets.Count > 0;

    private readonly List<Port> sources = new();   // machine outputs
    private readonly List<Port> targets = new();   // machine inputs
    private int turn;   // who goes first, so everyone gets a share when there isn't enough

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
        Capacity += pipe.Definition.Capacity;
        Speed = Mathf.Min(Speed, pipe.Definition.Speed);
    }

    public void AddPort(Build build, int node)
    {
        List<Port> ports = build.Definition.Nodes[node].Direction == NodeDirection.Output ? sources : targets;
        ports.Add(new Port { Build = build, Node = node });
    }

    // Takes over the share of an older network that this many of its pipes held
    public void TakeOver(PipeNetwork old, int pipes)
    {
        foreach (NodeState content in old.Contents)
        {
            int share = (int)((long)content.Amount * pipes / old.Pipes.Count);
            Put(content.Resource, Mathf.Min(share, Capacity - Amount), content.Temperature);
        }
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

    private void Collect(float deltaTime, bool fromGround)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            Port port = sources[(i + turn) % sources.Count];
            if (port.Build.TakesFromGround != fromGround) continue;

            int allowed = Mathf.Min(GetAllowance(port, deltaTime), Capacity - Amount);
            ResourceDefinition waiting = port.Build.Nodes[port.Node].Resource;
            if (allowed <= 0 || waiting == null || !HasRoomFor(waiting)) continue;

            int taken = port.Build.Extract(port.Node, allowed, out ResourceDefinition resource, out float temperature);
            Put(resource, taken, temperature);
            port.Allowance -= taken;
            PutIn += taken;
        }
    }

    private void Deliver(float deltaTime)
    {
        for (int i = 0; i < targets.Count; i++)
        {
            Port port = targets[(i + turn) % targets.Count];
            int allowed = GetAllowance(port, deltaTime);
            foreach (NodeState content in Contents)
            {
                int given = port.Build.Insert(port.Node, content.Resource,
                    Mathf.Min(allowed, content.Amount), content.Temperature);
                content.Remove(given);
                port.Allowance -= given;
                allowed -= given;
                TakenOut += given;
            }
        }
    }

    private int GetAllowance(Port port, float deltaTime)
    {
        // Doesn't save up more than one unit on top, or a port would let a burst through after a pause
        port.Allowance = Mathf.Min(port.Allowance, 1f) + Speed * deltaTime;
        return Mathf.FloorToInt(port.Allowance);
    }

    // Items can travel together, fluids can't
    private bool HasRoomFor(ResourceDefinition resource) =>
        Kind == ResourceKind.Item || Contents.TrueForAll(c => c.Amount <= 0 || c.Resource == resource);

    private void Put(ResourceDefinition resource, int amount, float temperature)
    {
        if (amount <= 0) return;
        NodeState content = Contents.Find(c => c.Resource == resource);
        if (content == null) Contents.Add(content = new NodeState());
        content.Add(resource, amount, temperature);
    }
}
