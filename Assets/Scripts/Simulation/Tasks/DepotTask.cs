using UnityEngine;

public enum DepotPhase { Loading, Leaving, Away, Returning }

// Sells what comes in. It is loaded into a vehicle, and that pays when it drives off. What arrives in the
// meantime waits on the platform.
public class DepotTask : BuildTask
{
    private const float RefusedTime = 2f;   // seconds the sign keeps saying that something can't be sold

    public DepotTaskDefinition Definition { get; }
    public DepotPhase Phase { get; private set; }
    public Stock Platform { get; } = new();
    public Stock Load { get; } = new();      // in the vehicle
    public float TimeLeft => Mathf.Max(0f, Definition.LongestWait - waitTime);   // until it leaves partly loaded

    // What came in last that nobody buys, null = nothing. It stays in the pipe and blocks it.
    public ResourceDefinition Refused => refusedTime > 0f ? refused : null;

    public override BuildStatus Status => BuildStatus.Working;
    public override float Level => (float)Load.Amount / Definition.Carries;
    public override float Progress => JobTime > 0f ? Mathf.Clamp01(phaseTime / JobTime) : 1f;   // of the phase

    public override float JobTime => Phase switch
    {
        DepotPhase.Leaving => Definition.LeaveTime,
        DepotPhase.Away => Definition.AwayTime,
        DepotPhase.Returning => Definition.ReturnTime,
        _ => Definition.LongestWait
    };

    private float phaseTime;     // seconds since the phase began
    private float waitTime;      // seconds since the first thing was loaded
    private float allowance;     // how much may still be loaded in this step
    private ResourceDefinition refused;
    private float refusedTime;

    public DepotTask(Build build, DepotTaskDefinition definition) : base(build) => Definition = definition;

    public override int Insert(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (!resource.CanBeSold)
        {
            refused = resource;
            refusedTime = RefusedTime;
            return 0;
        }

        // A tank truck takes one fluid at a time
        bool wouldMix = resource.Kind == ResourceKind.Fluid &&
            (Platform.HoldsOtherThan(resource) || Load.HoldsOtherThan(resource));
        if (wouldMix) return 0;

        int accepted = Mathf.Clamp(Build.GetInputCapacity(0) - Platform.Amount, 0, amount);
        Platform.Add(resource, accepted, temperature);
        return accepted;
    }

    public override void AddTo(ControlBoard board)
    {
        board.AddPercent("Platform", () => "Platform, how full", () => (float)Platform.Amount / Build.GetInputCapacity(0));
        board.AddPercent("Load", () => "Load of the vehicle", () => Level);
        board.AddOnOff("IsHere", "Vehicle is here", () => Phase == DepotPhase.Loading);
    }

    public override void Tick(float deltaTime)
    {
        refusedTime -= deltaTime;
        phaseTime += deltaTime;
        if (Phase == DepotPhase.Loading) LoadVehicle(deltaTime);
        else if (phaseTime >= JobTime) StartPhase(Phase == DepotPhase.Returning ? DepotPhase.Loading : Phase + 1);
    }

    private void LoadVehicle(float deltaTime)
    {
        if (!Build.IsOn) return;   // it waits
        allowance = Mathf.Min(allowance, 1f) + Definition.Carries / Definition.LoadTime * deltaTime;
        int before = Load.Amount;
        Platform.MoveTo(Load, Mathf.Min((int)allowance, Definition.Carries - before));
        allowance -= Load.Amount - before;
        if (Load.Amount == 0) return;

        waitTime += deltaTime;
        if (Load.Amount < Definition.Carries && waitTime < Definition.LongestWait) return;
        World?.Wallet.Earn(GetWorth(), Build);
        StartPhase(DepotPhase.Leaving);
    }

    private void StartPhase(DepotPhase next)
    {
        Phase = next;
        phaseTime = 0f;
        waitTime = 0f;
        if (next == DepotPhase.Away) Load.Clear();
    }

    // What the load earns in this air. Rounded up, so even a single stone is worth something.
    public long GetWorth()
    {
        double worth = 0.0;
        foreach (NodeState content in Load.Contents) worth += (double)content.Resource.Price * content.Amount;
        worth *= World?.Air.PriceFactor ?? 1f;
        return (long)System.Math.Ceiling(worth - 0.001);   // rounding errors shouldn't add a whole one
    }
}
