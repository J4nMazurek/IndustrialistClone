// For Sandbox mode: everything that comes in is gone, without money or pollution. Only the pipes say how fast that goes.
public class TrashTask : BuildTask
{
    public float PerSecond => counter.PerSecond;

    private readonly FlowCounter counter = new();

    public override BuildStatus Status => LacksPower ? BuildStatus.NoPower : BuildStatus.Working;

    public TrashTask(Build build) : base(build) { }

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (!Build.CanRun) return 0;
        counter.Add(amount);
        return amount;
    }

    public override void Tick(float deltaTime) => counter.NextStep();

    public override void AddTo(ControlBoard board) => board.AddNumber("Flow", () => "Thrown away", "/s", 0f, 10000f, () => PerSecond);
}
