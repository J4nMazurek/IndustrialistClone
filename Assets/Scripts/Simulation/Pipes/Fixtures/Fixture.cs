using System;
using UnityEngine;

// The inside of a pipe fixture, like an overflow or a splitter. The line stops in it: every port has a short piece of pipe
// of its own, which is part of the line in front of it. The network of an input offers what it has to Insert, and the
// fixture puts that straight into the networks of its outputs. So it never holds anything, and mixed items, heat and
// blocked lines work the way they do in any other pipe.
// The first port is the way in and the second one straight on. The sides come after that.
public abstract class Fixture : InnerPipes
{
    protected Build Build { get; }
    protected FixtureOutput[] Outputs { get; }

    private readonly Pipe[] ends;   // the same order as the ports
    private readonly FlowCounter counter = new();

    // What the player set by clicking it, 0 = the way it is placed
    public virtual int Setting { get; set; }
    public virtual int SettingCount => 1;
    public bool CanSwitch => SettingCount > 1;

    public virtual bool IsClosed => false;   // the player shut it

    protected int Turn { get; set; }         // which output is next when there is less than one for each

    public float Flow => counter.PerSecond;  // through all of it together
    public float StraightFlow => Outputs.Length > 0 ? Outputs[0].Flow : 0f;
    public float SideFlow => Flow - StraightFlow;

    protected Fixture(Build build)
    {
        Build = build;
        NodeDefinition[] nodes = build.Definition.Nodes;
        ends = Array.ConvertAll(nodes, node => AddPipe(GetSide(node).Rotate(build.Rotation)));
        Pipe[] outputs = Array.FindAll(ends, end => nodes[Array.IndexOf(ends, end)].Direction == NodeDirection.Output);
        Outputs = Array.ConvertAll(outputs, end => new FixtureOutput(end));
    }

    public static Fixture Create(Build build) => build.Definition.Fixture.Kind switch
    {
        FixtureKind.Valve => new Valve(build),
        FixtureKind.Filter => new Filter(build),
        FixtureKind.Overflow => new Overflow(build),
        FixtureKind.Splitter => new Splitter(build),
        FixtureKind.Merger => new Merger(build),
        FixtureKind.HeatGate => new HeatGate(build),
        FixtureKind.Drain => new Drain(build),
        _ => new OneWay(build)
    };

    // Fixtures are always one cell, so the cell in front of a port tells its side
    protected static PipeSides GetSide(NodeDefinition node) => Vector2Int.zero.Towards(node.PipeCell);

    protected Pipe AddPipe(PipeSides sides)
    {
        Pipe pipe = new(Build.InstanceID, Build.Definition.Fixture.Pipe, Build.Position, pipes.Count + 1)
        {
            Connections = sides
        };
        pipes.Add(pipe);
        return pipe;
    }

    public virtual Pipe GetEnd(int nodeIndex) => ends[nodeIndex];

    // Every step of the world, before the pipes
    public virtual void Tick(float deltaTime)
    {
        counter.NextStep();
        foreach (FixtureOutput output in Outputs) output.NextStep(deltaTime);
    }

    // The network of this input has something for it. Returns how much it took.
    public int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        int passed = Pass(nodeIndex, resource, amount, temperature);
        counter.Add(passed);
        return passed;
    }

    protected abstract int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature);

    // Shares it evenly over the outputs from this one on. What one of them can't take goes to the others.
    protected int Spread(int firstOutput, ResourceDefinition resource, int amount, float temperature)
    {
        int left = amount;
        while (left > 0)
        {
            int open = 0;
            for (int i = firstOutput; i < Outputs.Length; i++)
                if (Outputs[i].GetRoom(resource) > 0) open++;
            if (open == 0) break;

            bool takesTurns = left < open;
            int share = takesTurns ? 1 : left / open;
            int start = takesTurns ? Turn : 0;
            int count = Outputs.Length - firstOutput;
            for (int i = 0; i < count && left > 0; i++)
            {
                int index = firstOutput + (start + i) % count;
                int given = Outputs[index].Put(resource, Mathf.Min(share, left), temperature);
                left -= given;
                if (takesTurns && given > 0) Turn = index - firstOutput + 1;
            }
        }
        return amount - left;
    }

    // Catches setup mistakes when the game starts
    public static void Check(BuildDefinition definition)
    {
        if (definition.Size != Vector2Int.one)
            throw new InvalidOperationException($"{definition.name} is a pipe fixture, so it has to be one cell");
        if (definition.Fixture.Pipe == null)
            throw new InvalidOperationException($"{definition.name} is a pipe fixture without a pipe");

        PipeSides sides = PipeSides.None;
        foreach (NodeDefinition node in definition.Nodes)
        {
            PipeSides side = GetSide(node);
            if (side == PipeSides.None || sides.Has(side) || node.Kind != definition.Fixture.Pipe.Kind)
                throw new InvalidOperationException($"{definition.name} has a node at {node.PipeCell} that doesn't fit");
            sides |= side;
        }
        if (sides == PipeSides.None) throw new InvalidOperationException($"{definition.name} has no nodes");
    }
}
