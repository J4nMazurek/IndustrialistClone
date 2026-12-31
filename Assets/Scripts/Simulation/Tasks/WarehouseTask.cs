using System.Collections.Generic;
using UnityEngine;

// Holds many kinds of items together. The player picks which one comes out, and without a choice they take turns.
public class WarehouseTask : BuildTask, IHasWays
{
    private const int Store = 0, Fetch = 1;

    public Stock Stock { get; } = new();          // without what stands ready at the exit
    public NodeState Exit => Build.GetOutput(0);
    public int Amount => Stock.Amount + Exit.Amount;
    public int Capacity => Build.GetInputCapacity(0);

    public override BuildStatus Status => LacksPower ? BuildStatus.NoPower : BuildStatus.Working;
    public override float Level => (float)Amount / Capacity;
    public IReadOnlyList<long> Passed => passed;

    private readonly long[] passed = new long[2];
    private int turn;   // which kind goes out next without a choice

    public WarehouseTask(Build build) : base(build) { }

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        int accepted = Mathf.Min(amount, Capacity - Amount);
        if (LacksPower || accepted <= 0) return 0;
        Stock.Add(resource, accepted, temperature);
        passed[Store] += accepted;
        return accepted;
    }

    public override void Tick(float deltaTime)
    {
        if (LacksPower) return;

        // The player picked something else, so what stood ready goes back
        if (Exit.Resource != null && Build.Choice != null && Exit.Resource != Build.Choice)
        {
            Stock.Add(Exit.Resource, Exit.Amount, Exit.Temperature);
            Exit.Clear();
        }

        ResourceDefinition wanted = Exit.Resource ?? Build.Choice ?? PickNext();
        if (wanted == null) return;
        passed[Fetch] += Stock.MoveTo(Exit, wanted, Build.GetOutputCapacity(0) - Exit.Amount);
    }

    public override ResourceDefinition GetPortResource(int nodeIndex) =>
        Build.Definition.Nodes[nodeIndex].Direction == NodeDirection.Output ? Build.Choice : null;

    private ResourceDefinition PickNext()
    {
        if (Stock.Contents.Count == 0) return null;
        turn = (turn + 1) % Stock.Contents.Count;
        return Stock.Contents[turn].Resource;
    }

    public override void AddTo(ControlBoard board) => board.AddPercent("Level", () => "How full", () => Level);

    public int GetAmount(ResourceDefinition resource) =>
        Stock.GetAmount(resource) + (Exit.Resource == resource ? Exit.Amount : 0);
}
