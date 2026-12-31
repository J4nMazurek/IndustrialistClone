using System.Collections.Generic;
using UnityEngine;

// Sends the item the player picked to its first output, straight on, and the rest to the others.
// Without a choice it splits everything evenly. It only takes an item in when there is room where it has to go,
// so an item that is stuck waits in the pipe and the others still get past.
public class SorterTask : BuildTask, IHasWays
{
    public override BuildStatus Status => LacksPower ? BuildStatus.NoPower : BuildStatus.Working;
    public IReadOnlyList<long> Passed => passed;

    private readonly SorterTaskDefinition definition;
    [NotSaved] private readonly int[] outputs;       // nodes
    private readonly long[] passed;       // by output
    [NotSaved] private readonly bool[] isConnected;
    [NotSaved] private int seenRevision = -1;        // of the world, when isConnected was worked out
    private float allowance;              // how many items may still pass in this step
    private int turn;                     // which output goes first when it splits

    public SorterTask(Build build, SorterTaskDefinition definition) : base(build)
    {
        this.definition = definition;
        List<int> found = new();
        for (int i = 0; i < build.Definition.Nodes.Length; i++)
            if (build.Definition.Nodes[i].Direction == NodeDirection.Output) found.Add(i);
        outputs = found.ToArray();
        passed = new long[outputs.Length];
        isConnected = new bool[outputs.Length];
    }

    public override void Tick(float deltaTime)
    {
        // Doesn't save up, or a burst would come through after a pause
        allowance = LacksPower ? 0f : Mathf.Min(allowance, 1f) + definition.Speed * Build.WorkSpeed * deltaTime;
        if (World == null || seenRevision == World.Revision) return;
        seenRevision = World.Revision;
        for (int i = 0; i < outputs.Length; i++) isConnected[i] = LeadsSomewhere(outputs[i]);
    }

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        amount = Mathf.Min(amount, (int)allowance);
        if (amount <= 0) return 0;

        int accepted;
        if (Build.Choice == null) accepted = Split(resource, amount, temperature, 0);
        else if (Build.Choice == resource) accepted = Put(0, resource, amount, temperature);
        else accepted = Split(resource, amount, temperature, 1);
        allowance -= accepted;
        return accepted;
    }

    public override ResourceDefinition GetPortResource(int nodeIndex) => nodeIndex == outputs[0] ? Build.Choice : null;

    // Evenly over the outputs from this one on. What doesn't fit in one goes to the others.
    private int Split(ResourceDefinition resource, int amount, float temperature, int first)
    {
        int count = outputs.Length - first;
        if (count <= 0) return 0;

        turn++;
        int left = amount;
        for (int i = 0; i < count; i++)
        {
            int share = Mathf.CeilToInt(left / (float)(count - i));
            left -= Put(first + (i + turn) % count, resource, share, temperature);
        }
        for (int i = 0; i < count && left > 0; i++)
            left -= Put(first + (i + turn) % count, resource, left, temperature);
        return amount - left;
    }

    private int Put(int output, ResourceDefinition resource, int amount, float temperature)
    {
        NodeState node = Build.Nodes[outputs[output]];
        bool isTaken = node.Resource != null && node.Resource != resource;   // a node holds one kind at a time
        if (isTaken || !isConnected[output]) return 0;

        int accepted = Mathf.Min(amount, Build.GetOutputCapacity(output) - node.Amount);
        if (accepted <= 0) return 0;
        node.Add(resource, accepted, temperature);
        passed[output] += accepted;
        return accepted;
    }

    // Nothing goes to a side without a pipe, it would only fill up
    private bool LeadsSomewhere(int node)
    {
        NodeDefinition definition = Build.Definition.Nodes[node];
        Vector2Int own = Build.GetNodeCell(node);
        Vector2Int next = Build.GetPipeCell(node);
        return (World.TryGetPipe(next, own.Towards(next), out Pipe pipe) && pipe.Kind == definition.Kind) ||
            World.TryGetTouchingPort(definition, own, next, out _, out _);
    }
}
