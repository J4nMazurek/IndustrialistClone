using UnityEngine;

// Runs a boiler without a player, with the same wheels and levers on the desk. It gives a bit too much air, so it never
// smokes and never makes a mistake, but somebody at the desk gets more steam from the same coal.
public class BoilerAutomatic
{
    private const float OilOffAbove = 1.1f;   // times the coal that burns alone
    private const float CoalAhead = 3.5f;       // tons per hour more than there is air for, so there is always something to follow

    private readonly Boiler boiler;
    private readonly BoilerSettings settings;
    private float idleTime;   // seconds without anything to do

    public string Doing { get; private set; } = "";

    public BoilerAutomatic(Boiler boiler, BoilerSettings settings)
    {
        this.boiler = boiler;
        this.settings = settings;
    }

    public void Tick(float deltaTime)
    {
        BoilerControls controls = boiler.Controls;
        BoilerSupply supply = boiler.Supply;
        float load = supply.HasPower && !boiler.IsStopped && supply.CanWork ? GetLoad() : 0f;
        idleTime = load > 0f || boiler.IsStopped ? 0f : idleTime + deltaTime;
        bool isIdle = idleTime > settings.Automatic.IdleTime;

        controls.HasFans = !isIdle;
        TurnWheels(controls, load, deltaTime);
        if (boiler.IsStopped || !supply.HasPower) return;

        bool needsOil = load > 0f && boiler.CoalFlow < settings.Fire.BurnsAlone * OilOffAbove;
        controls.HasOil = needsOil && boiler.OilLock == null;
        if (load <= 0f) controls.HasMills = false;
        else if (boiler.OilBurners == 4) controls.HasMills = true;

        Doing = isIdle ? "Rests" : load <= 0f ? "Waits" : boiler.IsPurging ? "Blows the furnace clean"
            : !boiler.HasCoalFire ? "Lights the fire" : boiler.SteamFlow < 0.05f ? "Raises steam" : "Runs";
    }

    private float GetLoad()
    {
        Vector2 saves = settings.Automatic.SavesWater;
        float water = Mathf.InverseLerp(-saves.y, -saves.x, boiler.DrumLevel);
        BoilerSupply supply = boiler.Supply;
        float stock = Mathf.Min(supply.Coal, supply.Water, supply.Room) / settings.Automatic.Careful;
        return supply.Speed * Mathf.Clamp(Mathf.Min(water, stock), 0.1f, 1f);
    }

    // Air first and coal after it, and the other way round when it wants less
    private void TurnWheels(BoilerControls controls, float load, float deltaTime)
    {
        BoilerFlowSettings flow = settings.Flow;
        float step = settings.Automatic.WheelSpeed * deltaTime;
        float coal = boiler.HasFlame ? load * flow.FullCoal / flow.MostCoal : 0f;
        float burnsNow = (boiler.AirFlow / settings.Automatic.AirPerCoal + CoalAhead) / flow.MostCoal;
        controls.Coal = Mathf.MoveTowards(controls.Coal, Mathf.Min(coal, burnsNow), step);

        float fuel = Mathf.Max(boiler.CoalFlow, controls.HasMills ? Mathf.Min(coal, controls.Coal + 0.2f) * flow.MostCoal : 0f) * boiler.CoalQuality
            + boiler.OilBurners * 0.25f * settings.Fire.Oil;
        float air = Mathf.InverseLerp(flow.Air.x, flow.Air.y, fuel * settings.Automatic.AirPerCoal);
        controls.Air = Mathf.MoveTowards(controls.Air, air, step * 1.2f);
    }
}
