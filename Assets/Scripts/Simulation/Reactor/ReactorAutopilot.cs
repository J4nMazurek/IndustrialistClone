using UnityEngine;

// Runs a reactor without a player: it starts it, holds a set power and keeps the water in order.
// It gives the full output by itself, and somebody at the controls can go beyond that. It never needs a click: it also
// starts again after a stop and repairs the core.
public class ReactorAutopilot
{
    private const float SprayOn = 16.2f, SprayOff = 15.6f;   // MPa

    private readonly Reactor reactor;
    private readonly ReactorAutopilotSettings settings;
    private float ramp;            // the power it is going for right now
    private float stoppedTime;     // seconds since an emergency stop
    private float fuelWait;        // seconds until it tries again with the same fuel
    private float poorFuel;        // the rods it had when that didn't work

    public bool IsOn { get; private set; } = true;
    public float Knob { get; set; }                       // 0 to 1, where the player set it
    public string Doing { get; private set; } = "";       // for the screens
    public bool LacksFuel { get; private set; }           // there are too few rods in the core, or too weak ones

    public ReactorAutopilot(Reactor reactor, ReactorAutopilotSettings settings)
    {
        this.reactor = reactor;
        this.settings = settings;
        Knob = settings.StartsAt;
    }

    public float SetPower => Mathf.Lerp(settings.LeastPower, settings.MostPower, Knob);

    public void Switch(bool isOn)
    {
        if (isOn == IsOn) return;
        IsOn = isOn;
        ramp = reactor.Core.Power;
        stoppedTime = 0f;
        if (isOn) reactor.SwitchProtection(true);
        else LeaveValves();
        reactor.Note(isOn ? "Automatic is in control" : "You are in control");
    }

    // So nothing is left open that a player didn't open
    private void LeaveValves()
    {
        reactor.Water.HasSpray = false;
        reactor.Water.WantsRelief = false;
    }

    public void Tick(float deltaTime)
    {
        if (!IsOn) return;

        RunPumps();
        KeepWater();

        if (!reactor.HasPower) Doing = "WAITS FOR ELECTRICITY";
        else if (reactor.Damage.IsBroken) Repair(deltaTime);
        else if (reactor.IsStopped) WaitAfterStop(deltaTime);
        else if (NeedsFuel(deltaTime)) HoldRodsIn("WAITS FOR FUEL RODS");
        else if (!reactor.Water.IsWarm && reactor.Core.Power < 0.05f) HoldRodsIn("WARMS UP THE WATER");
        else RunRods(deltaTime);
    }

    private void RunPumps()
    {
        bool areAllRunning = System.Array.TrueForAll(reactor.Pumps, pump => pump.IsOn && !pump.IsTripped);
        foreach (ReactorPump pump in reactor.Pumps)
        {
            // One that got hot rests until it is cool again
            if (pump.IsTripped || (pump.HasTrouble && pump.Heat > 0.7f)) pump.IsOn = false;
            else if (pump.IsHealthy) pump.IsOn = true;
            pump.Target = areAllRunning ? settings.PumpSpeed : 1f;
        }
    }

    private void KeepWater()
    {
        ReactorWater water = reactor.Water;
        water.HasHeaters = !reactor.Damage.IsBroken;   // a damaged core has to cool down
        if (water.Pressure > SprayOn) water.HasSpray = true;
        else if (water.Pressure < SprayOff) water.HasSpray = false;
        water.WantsRelief = false;
        water.Feed = Mathf.Clamp01((1f - water.Level) * 10f);
        water.BoronIn = 0f;
        water.BoronOut = water.Boron > 1f ? 1f : 0f;
    }

    private void Repair(float deltaTime)
    {
        Doing = reactor.Damage.CanRepair ? "REPAIRS THE CORE" : "COOLS DOWN THE DAMAGED CORE";
        reactor.Damage.Repair(deltaTime * settings.RepairSpeed);
    }

    // Used up fuel can be too weak even with the rods all the way out. They go in then, because with the rods out
    // fresh fuel would make the power jump. It tries again after a while, as it can also be the xenon.
    private bool NeedsFuel(float deltaTime)
    {
        fuelWait -= deltaTime;
        if (reactor.Fuel.Rods > poorFuel + 0.5f) fuelWait = 0f;
        if (reactor.Rods.Average > 0.98f && reactor.Core.Power < 0.1f && reactor.Core.Growth <= 0f)
        {
            fuelWait = settings.TriesAgainAfter;
            poorFuel = reactor.Fuel.Rods;
        }
        else if (reactor.Core.Power > 0.2f) poorFuel = 0f;
        bool holdsRodsIn = !reactor.Fuel.CanStart || fuelWait > 0f;
        LacksFuel = holdsRodsIn || reactor.Fuel.Rods <= poorFuel;   // also while it tries again
        return holdsRodsIn;
    }

    private void HoldRodsIn(string reason)
    {
        Doing = reason;
        ramp = 0f;
        reactor.Rods.SetAll(0f);
    }

    private void WaitAfterStop(float deltaTime)
    {
        Doing = "COOLS DOWN AFTER A SCRAM";
        stoppedTime += deltaTime;
        ramp = 0f;
        if (stoppedTime < settings.WaitsAfterStop || !reactor.TryReset()) return;
        stoppedTime = 0f;
    }

    // Goes for a steady growth instead of straight for the power, like an operator with an eye on the period
    private void RunRods(float deltaTime)
    {
        ReactorCore core = reactor.Core;
        float room = Mathf.InverseLerp(settings.LowersBetween.y, settings.LowersBetween.x, reactor.Water.Temperature);
        room = Mathf.Min(room, 1f - reactor.MissingHeat);
        // Three pumps can carry it all, two can not
        room = Mathf.Min(room, reactor.Flow / reactor.Settings.Water.NormalFlow * 1.2f);
        float full = SetPower * (1f + reactor.Settings.Water.LosesToAir);   // what the air takes comes on top
        float goal = Mathf.Max(full * room, 0.01f);
        ramp = Mathf.MoveTowards(Mathf.Max(ramp, core.Power * 0.8f), goal, deltaTime * settings.RaisesPower);
        ramp = Mathf.Min(ramp, goal);
        Doing = room < 0.95f ? "LOWERS POWER, NOTHING TAKES THE HEAT"
            : core.Power < SetPower * 0.95f ? "RAISES THE POWER SLOWLY" : "HOLDS THE POWER";

        float wanted = Mathf.Log(Mathf.Max(ramp, 0.01f) / Mathf.Max(core.Power, 1e-5f)) / 10f;
        wanted = Mathf.Clamp(wanted, -0.05f, 1f / settings.ShortestPeriod);
        float speed = Mathf.Clamp((wanted - core.Growth) * settings.Strength, -settings.RodSpeed * 1.5f, settings.RodSpeed);
        reactor.Rods.SetAll(reactor.Rods.Average + speed * 0.01f);
    }
}
