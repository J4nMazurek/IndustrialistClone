using UnityEngine;

// What comes straight in goes first. The sides only fill up what is left.
public class Merger : Fixture
{
    private const int Main = 0;   // the port that goes first

    private float stepTime;
    private readonly bool[] hasPassed;   // in this step, by port. The networks come by in any order.
    private int step;

    public Merger(Build build) : base(build) => hasPassed = new bool[build.Definition.Nodes.Length];

    public override void Tick(float deltaTime)
    {
        base.Tick(deltaTime);
        stepTime = deltaTime;
        System.Array.Clear(hasPassed, 0, hasPassed.Length);
        step++;
    }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        hasPassed[nodeIndex] = true;
        if (nodeIndex != Main) amount = Mathf.Min(amount, GetRoomForSide(nodeIndex, resource));
        return Outputs[0].Put(resource, amount, temperature);
    }

    private int GetRoomForSide(int nodeIndex, ResourceDefinition resource)
    {
        int room = Outputs[0].GetRoom(resource);
        room -= GetWish(Main, resource);

        // With two sides each gets half, and the odd one goes to either in turn
        for (int i = 0; i < hasPassed.Length; i++)
        {
            if (i == Main || i == nodeIndex) continue;
            int half = (room + (nodeIndex + step) % 2) / 2;
            room = Mathf.Max(half, room - GetWish(i, resource));
        }
        return room;
    }

    // How much the line at this input can still give in this step
    private int GetWish(int nodeIndex, ResourceDefinition resource)
    {
        PipeNetwork network = GetEnd(nodeIndex).Network;
        bool isInput = Build.Definition.Nodes[nodeIndex].Direction == NodeDirection.Input;
        if (!isInput || hasPassed[nodeIndex] || network == null) return 0;

        int waiting = 0;
        foreach (NodeState content in network.Contents)
        {
            if (content.Amount <= 0 || Outputs[0].GetRoom(content.Resource) <= 0) continue;
            if (resource.Kind == ResourceKind.Fluid && content.Resource != resource) return int.MaxValue / 2;   // they can't mix
            waiting += content.Amount;
        }
        return Mathf.Min(waiting, Mathf.FloorToInt(network.Speed * stepTime + 1f));
    }
}
