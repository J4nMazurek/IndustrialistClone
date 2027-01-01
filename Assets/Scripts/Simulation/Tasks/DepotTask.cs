using UnityEngine;

public enum DepotPhase { Loading, Leaving, Away, Returning }

// Sells what comes in. It is loaded into a vehicle, and that pays when it drives off. What arrives in the
// meantime waits on the platform. It also takes waste, and then the player pays at that moment.
public class DepotTask : BuildTask
{
    private const float RefusedTime = 2f;   // seconds the sign keeps saying that something can't be sold

    public DepotTaskDefinition Definition { get; }
    public DepotPhase Phase { get; private set; }
    public Stock Platform { get; } = new();
    public Stock Load { get; } = new();      // in the vehicle
    public float TimeLeft => Mathf.Max(0f, Definition.LongestWait - waitTime);   // until it leaves partly loaded

    // What came in last that it doesn't take, null = nothing. It stays in the pipe and blocks it.
    // That is something nobody wants, or waste that there is no money for.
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
        if (!resource.CanBeSold && !resource.IsWaste) return Refuse(resource);

        // A tank truck takes one fluid at a time
        bool wouldMix = resource.Kind == ResourceKind.Fluid &&
            (Platform.HoldsOtherThan(resource) || Load.HoldsOtherThan(resource));
        if (wouldMix) return 0;

        int accepted = Mathf.Clamp(Build.GetInputCapacity(0) - Platform.Amount, 0, amount);
        if (resource.IsWaste && accepted > 0)
        {
            accepted = Mathf.Min(accepted, GetPayable(resource));
            if (accepted == 0) return Refuse(resource);
        }
        Platform.Add(resource, accepted, temperature);
        return accepted;
    }

    private int Refuse(ResourceDefinition resource)
    {
        refused = resource;
        refusedTime = RefusedTime;
        return 0;
    }

    // How much more of this waste there is money for, together with everything that is here already
    private int GetPayable(ResourceDefinition waste)
    {
        const long Rounding = 1;   // a load is rounded to whole dollars
        if (World == null || World.IsSandbox) return int.MaxValue;
        long money = World.Wallet.Money - World.Wallet.Debt + GetWorth(Load) + GetWorth(Platform) - Rounding;
        return (int)System.Math.Clamp(System.Math.Floor(money / -(double)waste.Price), 0.0, int.MaxValue);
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
        World?.Wallet.Earn(GetWorth(Load), Build);
        StartPhase(DepotPhase.Leaving);
    }

    private void StartPhase(DepotPhase next)
    {
        Phase = next;
        phaseTime = 0f;
        waitTime = 0f;
        if (next == DepotPhase.Away) Load.Clear();
    }

    // What a load earns in this air, less than 0 if it costs money. Dirty air doesn't make it cheaper to hand in waste.
    public long GetWorth(Stock load)
    {
        double worth = 0.0;
        foreach (NodeState content in load.Contents)
        {
            double price = (double)content.Resource.Price * content.Amount;
            if (!content.Resource.IsWaste) worth += price * (World?.Air.PriceFactor ?? 1f);
            else if (World is not { IsSandbox: true }) worth += price;
        }
        // Away from 0, so even a single stone is worth something. Rounding errors shouldn't add a whole dollar.
        return (long)(worth < 0.0 ? System.Math.Floor(worth + 0.001) : System.Math.Ceiling(worth - 0.001));
    }
}
