using System;
using UnityEngine;

// Links the Reactor to its building: coolant and fuel rods come in at the ports, hot coolant and spent fuel
// go out. Its recipe only says what those are.
public class ReactorTask : BuildTask
{
    // Places in the recipe
    private const int Coolant = 0, FuelRod = 1;
    private const int HotCoolant = 0, SpentFuel = 1;

    private float heatWaiting;    // coolant that is heated but isn't a whole number yet
    private float feedWaiting;    // the same for the coolant the reactor drinks itself

    public Reactor Reactor { get; }
    public bool HasRoomLights { get; set; } = true;
    public float CoolantFlow { get; private set; }   // per second, smoothed

    public override bool RunsRecipe => false;

    public ReactorTask(Build build, ReactorSettings settings) : base(build)
    {
        Reactor = new Reactor(settings, build.InstanceID);
    }

    public override void AddTo(ControlBoard board) => ReactorBoard.AddTo(board, this);

    public bool HasPower => Build.CanRun;
    public float NeedsKilowatts => Build.Definition.Power.Kilowatts;
    public int RodsWaiting => Build.GetInput(FuelRod).Amount;
    public int SpentWaiting => Build.GetOutput(SpentFuel).Amount;
    private bool IsRunningOut => RodsWaiting == 0 && Reactor.Fuel.Filled < Reactor.Settings.Safety.LowFuel;
    public bool IsOutputFull => Build.GetOutput(HotCoolant).Amount >= Build.GetOutputCapacity(HotCoolant);

    public override void Tick(float deltaTime)
    {
        MoveFuel();
        float wanted = Reactor.BeginTick(deltaTime, HasPower);
        float given = HeatCoolant(wanted, deltaTime);
        Feed(deltaTime);
        Reactor.EndTick(deltaTime, wanted, given);
    }

    public override bool Accepts(int inputSlot, ResourceDefinition resource) => inputSlot == FuelRod && FindFuel(resource) != null;

    private ReactorFuelKind FindFuel(ResourceDefinition resource) =>
        Array.Find(Reactor.Settings.Fuel.Kinds, kind => kind.Rod == resource);

    private void MoveFuel()
    {
        ReactorFuel fuel = Reactor.Fuel;
        NodeState rods = Build.GetInput(FuelRod);
        if (rods.Amount > 0 && HasPower && Reactor.CanLoadFuel)
        {
            fuel.Load(FindFuel(rods.Resource)?.Lasts ?? 1f);
            rods.Remove(1);
        }

        NodeState spent = Build.GetOutput(SpentFuel);
        if (!fuel.HasSpent || spent.Amount >= Build.GetOutputCapacity(SpentFuel)) return;
        ResourceDefinition resource = Build.ActiveRecipe.Outputs[SpentFuel].Resource;
        spent.Add(resource, 1, resource.Temperature);
        fuel.TakeSpent(1);
    }

    // Returns how much heat the coolant took. That can be less, if there is too little of it or no room for it.
    private float HeatCoolant(float wantedHeat, float deltaTime)
    {
        NodeState cold = Build.GetInput(Coolant);
        NodeState hot = Build.GetOutput(HotCoolant);
        ReactorWaterSettings water = Reactor.Settings.Water;
        float outlet = Reactor.Water.OutletTemperature;
        float surroundings = GameRules.Heat.Surroundings;

        // Coolant that is warm already takes less heat, so more of it is needed
        float normalRise = water.Normal - water.OutletColder - surroundings;
        float rise = Mathf.Max(outlet - (cold.Amount > 0 ? cold.Temperature : surroundings), 20f);
        float perSecond = wantedHeat * water.CoolantPerSecond * normalRise / rise;

        heatWaiting += perSecond * deltaTime;
        int amount = Mathf.FloorToInt(heatWaiting);
        int moved = Mathf.Min(amount, cold.Amount, Build.GetOutputCapacity(HotCoolant) - hot.Amount);
        heatWaiting -= amount;
        CoolantFlow = Mathf.Lerp(CoolantFlow, moved / deltaTime, deltaTime);
        if (amount <= 0) return wantedHeat;   // too little to notice
        if (moved <= 0) return 0f;

        hot.Add(cold.Resource, moved, outlet);
        cold.Remove(moved);
        return wantedHeat * moved / amount;
    }

    // What the feed valve lets into the reactor itself
    private void Feed(float deltaTime)
    {
        feedWaiting += Reactor.Water.GetWantedFeed(deltaTime);
        int amount = Mathf.Min(Mathf.FloorToInt(feedWaiting), Build.GetInput(Coolant).Amount);
        feedWaiting -= Mathf.Floor(feedWaiting);
        if (amount <= 0) return;
        Build.GetInput(Coolant).Remove(amount);
        Reactor.Water.AddCoolant(amount);
    }

    public override BuildStatus GetStatus(out int slot)
    {
        slot = 0;
        if (Build.NeedsPower && !Build.HasPower) return BuildStatus.NoPower;
        if (Reactor.Water.HeatOut > 0.01f) return BuildStatus.Working;
        if (IsOutputFull) return BuildStatus.OutputFull;
        bool needsFuel = !Reactor.Fuel.CanStart || (Reactor.Autopilot.IsOn && Reactor.Autopilot.LacksFuel);
        if (needsFuel && RodsWaiting == 0)
        {
            slot = FuelRod;
            return BuildStatus.MissingInput;
        }
        return Reactor.IsHeatStuck ? BuildStatus.MissingInput : BuildStatus.Working;
    }

    public override Alarms Alarms => Reactor.Alarms;
    public override Damage Damage => Reactor.Damage;

    // A copy starts cold and on automatic, whoever was in control here
    public override object CopySettings() =>
        (Build.GetWithoutLogic("Power", Reactor.Autopilot.Knob * 100f) / 100f, HasRoomLights);

    public override void PasteSettings(object settings) =>
        (Reactor.Autopilot.Knob, HasRoomLights) = ((float, bool))settings;

    public override bool HasProblem => Reactor.Damage.IsBroken || (Reactor.IsStopped && !Reactor.Autopilot.IsOn) || Reactor.Alarms.IsLoud;

    public override string StateText
    {
        get
        {
            if (Reactor.Damage.IsBroken)
                return Reactor.Autopilot.IsOn ? "The core is damaged. It cools down and repairs itself" : "The core is damaged. Repair it at the pool inside";
            if (Reactor.IsStopped && HasPower && !Reactor.Autopilot.IsOn)
                return $"Scram (emergency stop): {Reactor.StopReason}. Reset it in the control room";
            if (GetStatus(out _) != BuildStatus.Working) return null;
            if (Reactor.Water.HeatOut > 0.01f)
                return $"{Reactor.Core.Heat:0%} power, {(Reactor.Autopilot.IsOn ? "on automatic" : "controlled by hand")}" +
                    (IsRunningOut ? ". It runs out of fuel rods" : "");
            return Reactor.Autopilot.IsOn ? "Starting up by itself" : "Waits for somebody in the control room";
        }
    }
}
