using UnityEngine;

// What the hand wheels and levers on the desk are set to. The player and the automatic move the same ones.
public class BoilerControls
{
    public float Coal, Air;   // 0 to 1, the two hand wheels
    public bool HasFans, HasOil, HasMills;
}

// What the building around the boiler has to offer in this step
public struct BoilerSupply
{
    private const float Enough = 0.2f;

    public bool HasPower;
    public float Speed;                      // 0 to 1, less with too little power
    public float Coal, Water, Room;          // seconds until it runs out at full load. Room is for steam and flue gas.
    public bool CanWork => Coal > Enough && Water > Enough && Room > Enough;
}

// A coal boiler: mills blow coal into the fire, fans give it air, the heat turns the water from the drum into steam.
// Flows are in tons per hour, like on the gauges. 1 is full load for everything without a unit.
public class Boiler
{
    private readonly BoilerSettings settings;
    private readonly BoilerFireSettings fire;
    private readonly float seed;      // so two boilers don't do the same
    private float purged;             // seconds
    private float oilTime;            // seconds the oil burners are on
    private float weakTime;           // seconds the fire can't keep itself going
    private float slowAir;            // the fan behind the furnace follows the one in front
    private float feed;               // what the pump would give with enough water
    private float bonusLeft;          // seconds
    private float stoppedTime;

    public BoilerControls Controls { get; } = new();
    public HandControl Hands { get; }
    public BoilerAutomatic Automatic { get; }
    public Alarms Alarms { get; }
    public BoilerSettings Settings => settings;
    public BoilerSupply Supply { get; private set; }
    public float Time { get; private set; }

    public float CoalFlow { get; private set; }
    public float AirFlow { get; private set; }
    public float Fire { get; private set; }             // heat, 1 = full load
    public float AirPerCoal { get; private set; }       // tons for a ton
    public float CO2 { get; private set; }              // percent
    public float Smoke { get; private set; }            // percent
    public float Draught { get; private set; }          // mm water gauge, below 0 = nothing blows out of the furnace
    public float FlueTemperature { get; private set; } = 20f;

    public float Pressure { get; private set; }         // bar
    public float SteamTemperature { get; private set; } = 20f;
    public float SteamFlow { get; private set; }        // 1 = full load
    public float FeedFlow { get; private set; }         // the same
    public float DrumLevel { get; private set; }        // mm from the middle
    private float drumWater, lastPressure;

    public bool HasFans => Controls.HasFans && Supply.HasPower;
    public bool IsPurged => purged >= settings.Safety.PurgeTime;
    public bool IsPurging => HasFans && !IsPurged;
    public int OilBurners { get; private set; }         // how many are lit, 0 to 4
    public bool HasCoalFire { get; private set; }
    public bool HasFlame => OilBurners > 0 || HasCoalFire;
    public bool HasLostFlame { get; private set; }      // until there is one again
    public bool IsValveOpen { get; private set; }       // the safety valves on the roof
    public bool IsGood { get; private set; }            // the fire is just right
    public float Bonus { get; private set; }            // more steam from the same coal
    public bool IsStopped { get; private set; }
    public string StopReason { get; private set; } = "";
    public bool IsWhistling { get; set; }

    // Something of the coal is a bit better or worse all the time. Never seen, only what it does.
    public float CoalQuality { get; private set; } = 1f;

    public Boiler(BoilerSettings settings, int seed)
    {
        this.settings = settings;
        this.seed = seed * 7.31f % 1000f;
        fire = settings.Fire;
        Hands = new HandControl(settings.Hands);
        Automatic = new BoilerAutomatic(this, settings);
        Alarms = BoilerAlarms.Create(this, settings.Safety);
    }

    public void Tick(float deltaTime, BoilerSupply supply)
    {
        Supply = supply;
        Time += deltaTime;
        CoalQuality = 1f + fire.CoalVaries * (2f * Noise(1f / fire.VariesTime) - 1f);

        Hands.Tick(deltaTime, IsGood && SteamFlow >= 0.98f && !IsValveOpen);
        if (Hands.IsAutomatic) Automatic.Tick(deltaTime);
        MoveCoalAndAir(deltaTime);
        KeepFlame(deltaTime);
        Burn(deltaTime);
        MakeSteam(deltaTime);
        FeedDrum(deltaTime);
        CheckFire(deltaTime);
        CheckStop(deltaTime);
        Alarms.Tick(deltaTime);
    }

    // 0 to 1, slowly back and forth
    public float Noise(float perSecond)
    {
        float place = (Time + seed) * perSecond * 2f * Mathf.PI;
        return 0.5f + 0.3f * Mathf.Sin(place) + 0.2f * Mathf.Sin(place * 1.73f + seed);
    }

    private static float Follow(float now, float wanted, float seconds, float deltaTime) =>
        Mathf.Lerp(now, wanted, 1f - Mathf.Exp(-deltaTime / seconds));

    private void MoveCoalAndAir(float deltaTime)
    {
        BoilerFlowSettings flow = settings.Flow;
        bool hasMills = Controls.HasMills && Supply.HasPower && Supply.Coal > 0f;
        CoalFlow = Follow(CoalFlow, hasMills ? Controls.Coal * flow.MostCoal : 0f, flow.CoalTime, deltaTime);
        if (CoalFlow < 0.02f) CoalFlow = 0f;
        AirFlow = Follow(AirFlow, HasFans ? Mathf.Lerp(flow.Air.x, flow.Air.y, Controls.Air) : 0f, flow.AirTime, deltaTime);
        slowAir = Follow(slowAir, AirFlow, flow.AirTime * 2f, deltaTime);
        Draught = HasFans ? -1.5f + (AirFlow - slowAir) * settings.Flow.AirPushes + (Noise(0.7f) - 0.5f) * 0.6f : Follow(Draught, 0f, 1f, deltaTime);

        // Coal dust without a fire has to be blown out again
        if (!HasFans || (CoalFlow > 1f && !HasFlame)) purged = 0f;
        else purged += deltaTime;
    }

    private void KeepFlame(float deltaTime)
    {
        bool canLight = Controls.HasOil && HasFans && (IsPurged || HasFlame);
        oilTime = canLight ? oilTime + deltaTime : 0f;
        OilBurners = Mathf.Min(4, Mathf.FloorToInt(oilTime / fire.LightTime));

        float fuel = CoalFlow * CoalQuality + OilBurners * 0.25f * fire.Oil;
        AirPerCoal = fuel > 0.05f ? AirFlow / fuel : 0f;
        bool canBurnAlone = CoalFlow >= fire.BurnsAlone && AirPerCoal > 2f && AirPerCoal < fire.BlowsOutAbove;
        weakTime = canBurnAlone ? 0f : weakTime + deltaTime;

        bool hadFire = HasCoalFire;
        HasCoalFire = CoalFlow > 0.5f && HasFans && (OilBurners > 0 || (hadFire && weakTime < fire.HangsOn));
        if (HasCoalFire) HasLostFlame = false;
        else if (hadFire && CoalFlow > 1f && Controls.HasMills && HasFans) HasLostFlame = true;
        if (!HasFlame) Controls.HasMills = false;   // they stop by themselves, or the furnace fills up with coal dust
    }

    private void Burn(float deltaTime)
    {
        float fuel = HasFlame ? (HasCoalFire ? CoalFlow : 0f) + OilBurners * 0.25f * fire.Oil : 0f;
        float burnt = Mathf.Clamp01(AirPerCoal / fire.SmokesBelow);
        float extraAir = Mathf.Max(0f, AirPerCoal - settings.Automatic.AirPerCoal);
        float heat = fuel / settings.Flow.FullCoal * burnt * Mathf.Clamp(1f - extraAir * fire.ExtraAirCosts, 0.5f, 1f);
        Fire = Follow(Fire, heat, HasFlame ? fire.Lag : 0.5f, deltaTime);

        float co2 = 0f, smoke = 0f;
        if (fuel > 0f)
        {
            co2 = fire.MostCO2 * (AirPerCoal > fire.LeastAir ? fire.LeastAir / AirPerCoal : AirPerCoal / fire.LeastAir);
            smoke = 5f + Mathf.Clamp01((fire.SmokesBelow - AirPerCoal) / fire.SmokesBelow) * 230f;
        }
        else if (CoalFlow > 1f && HasLostFlame) smoke = 100f;
        CO2 = Follow(CO2, co2, 1.2f, deltaTime);
        Smoke = Mathf.Min(100f, Follow(Smoke, smoke, 1f, deltaTime));
        FlueTemperature = Follow(FlueTemperature, HasFlame ? 118f + 28f * Fire + (AirFlow - 280f) * 0.12f : 40f, HasFlame ? 6f : 60f, deltaTime);
    }

    private void MakeSteam(float deltaTime)
    {
        BoilerSteamSettings steam = settings.Steam;
        BoilerSafetySettings safety = settings.Safety;

        if (Pressure > safety.HighPressure.y) IsValveOpen = true;
        else if (Pressure < safety.HighPressure.z) IsValveOpen = false;

        float most = Mathf.Clamp01(Supply.Room) * (1f + fire.Bonus) * Supply.Speed;
        float wanted = Mathf.Min(most, Mathf.InverseLerp(steam.Leaves.x, steam.Leaves.y, Pressure) * (1f + fire.Bonus));
        SteamFlow = Follow(SteamFlow, wanted, 0.5f, deltaTime);
        if (SteamFlow < 0.002f || Supply.Room <= 0f) SteamFlow = 0f;

        float made = Fire * (1f + Bonus) - SteamFlow - (IsValveOpen ? safety.ValveFlow : 0f);
        float rise = Pressure < steam.Leaves.x && made > 0f ? steam.Rises.x : steam.Rises.y;
        Pressure = Mathf.Clamp(Pressure + (made * rise - (Fire < 0.05f ? steam.Cools : 0f)) * deltaTime, 0f, 80f);

        bool isHot = Fire > 0.05f;
        float temperature = steam.Temperature - 40f * (1f - Mathf.Clamp01(Fire)) + Mathf.Clamp(AirPerCoal - 10.5f, -3f, 4f) * steam.AirHeats * Mathf.Clamp01(Fire);
        SteamTemperature = Follow(SteamTemperature, isHot ? Mathf.Clamp(temperature, 250f, 590f) : 150f, isHot ? 5f : 60f, deltaTime);
    }

    private void FeedDrum(float deltaTime)
    {
        BoilerDrumSettings drum = settings.Drum;
        float leaves = SteamFlow + (IsValveOpen ? settings.Safety.ValveFlow : 0f);
        float wanted = Supply.HasPower ? Mathf.Clamp(leaves - drumWater * drum.PumpPull, 0f, 1.3f) : 0f;
        feed = Follow(feed, wanted, drum.PumpTime, deltaTime);
        FeedFlow = feed < 0.002f ? 0f : Mathf.Min(feed, Supply.Water / deltaTime);
        drumWater = Mathf.Clamp(drumWater + (FeedFlow - leaves) * drum.Fills * deltaTime, -150f, 150f);

        float change = (Pressure - lastPressure) / deltaTime;
        lastPressure = Pressure;
        float swelling = SteamFlow > 0.05f ? Mathf.Clamp(-change * drum.Swells, -40f, 40f) : 0f;
        DrumLevel = Mathf.Clamp(Follow(DrumLevel, drumWater + swelling, 0.8f, deltaTime), -150f, 150f);
    }

    private void CheckFire(float deltaTime)
    {
        IsGood = HasCoalFire && CoalFlow >= fire.BurnsAlone && CO2 >= fire.GoodCO2.x && CO2 <= fire.GoodCO2.y && Smoke < 20f;
        if (IsGood && Hands.IsByHand)
        {
            bonusLeft = fire.BonusStays;
            Bonus = Mathf.MoveTowards(Bonus, fire.Bonus, fire.Bonus / fire.BonusTime * deltaTime);
        }
        else if ((bonusLeft -= deltaTime) <= 0f) Bonus = Mathf.MoveTowards(Bonus, 0f, fire.Bonus / fire.BonusTime * deltaTime);
    }

    // ---- Stopping ----

    public void Stop(string reason)
    {
        if (!IsStopped) StopReason = reason;
        IsStopped = true;
        stoppedTime = 0f;
        Controls.HasMills = Controls.HasOil = false;
        Controls.HasFans = true;   // they blow it clean
    }

    // It never waits for anybody: the automatic starts it again
    private void CheckStop(float deltaTime)
    {
        if (!IsStopped && DrumLevel < -settings.Safety.TripLevel && HasFlame) Stop("The drum is nearly empty");
        if (!IsStopped) return;
        stoppedTime += deltaTime;
        if (stoppedTime < settings.Safety.RestartTime || DrumLevel < -settings.Safety.WrongLevel) return;
        IsStopped = false;
        Hands.Release();
    }

    // Why a lever can't go over now, null = it can
    public string OilLock => IsStopped ? "Stopped. It starts again by itself" : !HasFans ? "Switch on the fans first"
        : !IsPurged && !HasFlame && !Controls.HasOil ? $"The furnace isn't blown clean yet, {settings.Safety.PurgeTime - purged:0} s" : null;
    public string MillLock => IsStopped ? "Stopped. It starts again by itself" : !HasFlame && !Controls.HasMills ? "Light the oil burners first" : null;
}
