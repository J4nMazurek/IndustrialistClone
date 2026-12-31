using UnityEngine;

// Holds one resource: the first that comes in. Once it is empty it takes anything again.
public class StorageTask : BuildTask
{
    // Everything is in the output node right away, so it can go out as soon as it came in
    public NodeState Content => Build.GetOutput(0);
    public int Capacity => Build.GetOutputCapacity(0);

    public bool OnlyGas => definition.OnlyGas;
    public override BuildStatus Status => BuildStatus.Working;
    public override float Level => (float)Content.Amount / Capacity;

    public override bool CanSwitchOff => false;

    private readonly StorageTaskDefinition definition;

    public StorageTask(Build build, StorageTaskDefinition definition) : base(build) => this.definition = definition;

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (Content.Resource != null && Content.Resource != resource) return 0;
        if (OnlyGas && resource.PipeLook != FluidLook.Gas) return 0;

        int accepted = Mathf.Min(amount, Capacity - Content.Amount);
        if (accepted <= 0) return 0;
        Content.Add(resource, accepted, temperature);
        return accepted;
    }

    public override ResourceDefinition GetPortResource(int nodeIndex) => Content.Resource;
    public override float GetPortTemperature(ResourceDefinition resource) => Content.Temperature;

    public override void AddTo(ControlBoard board)
    {
        board.AddPercent("Level", () => Content.Resource != null ? Content.Resource.DisplayName + ", how full" : "How full", () => Level);
        if (Build.Definition.Handles(ResourceKind.Fluid))
            BuildSignals.AddTemperature(board, "Temperature", () => "Temperature", () => Content.Temperature);
    }

    // Like a pipe with as many cells as the tank covers, so a big full one stays hot for long
    public override void Tick(float deltaTime)
    {
        if (Content.Amount <= 0 || Content.Resource.Kind != ResourceKind.Fluid) return;
        Content.Temperature = Heat.CoolInPipes(Content.Temperature, deltaTime, Build.Size.x * Build.Size.y, Content.Amount);
    }
}
