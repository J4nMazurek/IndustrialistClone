using System;
using UnityEngine;

// A whole nuclear reactor, without the building around it: the core, the rods, the water, the pumps and what
// watches over them. ReactorTask links it to the ports of the building.
public class Reactor
{
    private readonly ReactorSettings settings;
    private readonly System.Random random;
    private float time;            // seconds since it was built
    private float graphTime;
    private bool wasBroken;

    public ReactorCore Core { get; }
    public ReactorRods Rods { get; }
    public ReactorWater Water { get; }
    public ReactorFuel Fuel { get; }
    public ReactorPump[] Pumps { get; } = new ReactorPump[4];
    public ReactorAutopilot Autopilot { get; }
    public ReactorAlarms Alarms { get; }
    public ReactorEvents Events { get; } = new();
    public ReactorSettings Settings => settings;

    public ValueGraph PowerGraph { get; } = new();
    public ValueGraph WaterGraph { get; } = new();
    public ValueGraph PressureGraph { get; } = new();
    public ValueGraph XenonGraph { get; } = new();

    public bool HasPower { get; private set; }
    public bool HasProtection { get; private set; } = true;    // it stops by itself
    public bool IsStopped { get; private set; }                // after an emergency stop, until somebody resets it
    public string StopReason { get; private set; }
    public float Damage { get; private set; }                  // of the core, 0 to 1
    public bool IsBroken { get; private set; }                 // stays that way until the core is repaired
    public float Repaired { get; private set; }                // 0 to 1, how far the repair is
    public float Flow { get; private set; }                    // through the core, 1 = all pumps at full speed
    public float MissingHeat { get; private set; }             // the part of its heat that nothing takes away, 0 to 1
    public float Time => time;

    public float HeatMegawatts => Core.Heat * settings.Core.Megawatts;
    public bool IsHeatStuck => MissingHeat > 0.5f && Core.Heat > 0.02f;

    public Reactor(ReactorSettings settings, int seed)
    {
        this.settings = settings;
        random = new System.Random(seed);
        Core = new ReactorCore(settings.Core);
        Rods = new ReactorRods(settings.Rods);
        Water = new ReactorWater(settings.Water);
        Fuel = new ReactorFuel(settings.Fuel);
        for (int i = 0; i < Pumps.Length; i++) Pumps[i] = new ReactorPump(settings.Pumps);
        Autopilot = new ReactorAutopilot(this, settings.Autopilot);
        Alarms = new ReactorAlarms(this, settings.Safety);
        Note("Reactor built");
    }

    public void Note(string text, ReactorAlertLevel level = ReactorAlertLevel.Note) => Events.Add(time, text, level);

    // ---- One step. The pipes have to say in between how much heat they took, see ReactorTask. ----

    // On automatic a running reactor gets its rods one by one, or a lot of fresh fuel at once makes the power jump
    public bool CanLoadFuel => HasPower && Fuel.CanLoad(Autopilot.IsOn && !Rods.AreIn ? settings.Autopilot.FuelPause : 0f);

    // The heat it wants to get rid of, 1 = 100 %
    public float BeginTick(float deltaTime, bool hasPower)
    {
        time += deltaTime;
        HasPower = hasPower;
        Autopilot.Tick(deltaTime);
        GiveTrouble(deltaTime);
        MovePumps(deltaTime);
        Rods.CanGoOut = !HasProtection || Core.Period <= 0f || Core.Period > settings.Safety.HoldsRodsBelow;
        Rods.Tick(deltaTime);
        return Water.GetWantedHeat(Flow);
    }

    public void EndTick(float deltaTime, float wantedHeat, float givenHeat)
    {
        float missing = wantedHeat > 0.005f ? 1f - givenHeat / wantedHeat : 0f;
        MissingHeat = Mathf.Lerp(MissingHeat, missing, deltaTime * 0.5f);

        Fuel.Tick(deltaTime, Core.Power);
        float cooling = Mathf.Lerp(0.12f, 1f, Mathf.Pow(Flow / settings.Water.NormalFlow, 0.8f)) * Mathf.Lerp(0.05f, 1f, Water.CoreCover)
            * Mathf.Lerp(1f, 0.4f, Water.Boiling);
        Core.Tick(deltaTime, Rods.Reactivity + Fuel.Reactivity + Water.BoronReactivity,
            Water.Temperature, settings.Water.Normal, Water.Boiling, cooling, Rods.HotSpot);
        Water.Tick(deltaTime, Core.HeatToWater, givenHeat, Flow, Core.Power, HasPower);

        MoveDamage(deltaTime);
        Alarms.Tick(deltaTime);
        Protect();
        AddToGraphs(deltaTime);
    }

    private void MovePumps(float deltaTime)
    {
        float speed = 0f;
        foreach (ReactorPump pump in Pumps)
        {
            bool wasTripped = pump.IsTripped;
            pump.Tick(deltaTime, HasPower);
            speed += pump.Speed / Pumps.Length;
            if (pump.IsTripped && !wasTripped)
                Note($"Pump {Array.IndexOf(Pumps, pump) + 1} is too hot and stopped", ReactorAlertLevel.Warning);
        }
        // Pumps can't get a hold on bubbles
        speed *= Mathf.Lerp(1f, 0.6f, Water.Boiling);
        Flow = Mathf.Max(speed, settings.Pumps.NaturalFlow);
    }

    // Now and then a pump needs attention
    private void GiveTrouble(float deltaTime)
    {
        if (settings.Pumps.TroubleEvery <= 0f || Core.Power < 0.1f) return;
        if (random.NextDouble() >= deltaTime / (settings.Pumps.TroubleEvery * 60f)) return;

        int unlucky = random.Next(Pumps.Length);
        if (!Pumps[unlucky].IsOn || !Pumps[unlucky].IsHealthy) return;
        Pumps[unlucky].GiveTrouble();
        Note($"Pump {unlucky + 1} runs hot{(Autopilot.IsOn ? "" : ". Switch it off to cool")}", ReactorAlertLevel.Warning);
    }

    // ---- Safety ----

    // Always works, also without power: the rods fall in
    public void Stop(string reason)
    {
        if (IsStopped) return;
        IsStopped = true;
        StopReason = reason;
        Rods.Drop();
        Note($"Scram: {reason}", ReactorAlertLevel.Danger);
    }

    // By the player. The automatic mode would start it again, so that goes off too.
    public void StopByHand()
    {
        Autopilot.Switch(false);
        Stop("Button pressed");
    }

    public bool CanReset => IsStopped && !IsBroken && HasPower && Rods.AreIn && (!HasProtection || Alarms.FindStopReason() == null);

    public bool TryReset()
    {
        if (!CanReset) return false;
        IsStopped = false;
        StopReason = null;
        Rods.Release();
        Note("Scram is reset, the rods can move");
        return true;
    }

    public void SwitchProtection(bool isOn)
    {
        if (isOn == HasProtection) return;
        HasProtection = isOn;
        Note(isOn ? "Automatic scram is on" : "Automatic scram is OFF", isOn ? ReactorAlertLevel.Note : ReactorAlertLevel.Danger);
    }

    private void Protect()
    {
        if (IsStopped) return;
        if (!HasPower) Stop(Alarms.FindStopReason());   // what holds the rods up lets go
        else if (HasProtection && Alarms.FindStopReason() is string reason) Stop(reason);
    }

    // ---- Damage ----

    private void MoveDamage(float deltaTime)
    {
        ReactorSafetySettings safety = settings.Safety;
        float tooHot = Core.HottestFuel - safety.DamageFrom;
        if (tooHot > 0f) Damage = Mathf.Min(1f, Damage + tooHot * 0.01f * safety.DamageSpeed * deltaTime);

        // The automatic mode doesn't go on with a damaged core, but repairs it first
        if (Damage >= safety.BreaksAt || (Autopilot.IsOn && Damage > 0f)) IsBroken = true;
        if (IsBroken && !wasBroken)
        {
            Stop("The core is damaged");
            Water.HasHeaters = false;
            Note("Cooling the core down for a repair", ReactorAlertLevel.Danger);
        }
        wasBroken = IsBroken;
        if (!IsBroken || !HasPower) return;

        float degrees = safety.EmergencyCooling * deltaTime;
        Water.CoolTo(40f, degrees);
        Core.CoolTo(Water.Temperature + 10f, degrees * 4f);
    }

    public bool CanRepair => Damage > 0f && Rods.AreIn && IsStopped && Core.FuelTemperature < settings.Safety.RepairBelow;

    // For as long as the player holds the button at the pool. The automatic mode does it by itself.
    public void Repair(float deltaTime)
    {
        if (!CanRepair) return;
        Repaired += deltaTime / (settings.Safety.RepairTime * Mathf.Max(Damage, 0.1f));
        if (Repaired < 1f) return;

        Fuel.Lose(settings.Safety.FuelLost * Damage);
        Repaired = 0f;
        Damage = 0f;
        IsBroken = false;
        Note("The core is repaired");
    }

    private void AddToGraphs(float deltaTime)
    {
        graphTime -= deltaTime;
        if (graphTime > 0f) return;
        graphTime += settings.GraphStep;
        PowerGraph.Add(Core.Power);
        WaterGraph.Add(Water.Temperature);
        PressureGraph.Add(Water.Pressure);
        XenonGraph.Add(Core.Xenon);
    }
}
