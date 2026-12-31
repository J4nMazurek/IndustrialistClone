using UnityEngine;

// The water of a reactor: its temperature, pressure, level and boric acid, and the valves and heaters for that.
// The coolant from the pipes takes its heat away.
public class ReactorWater
{
    private const float SteamRoom = 0.4f;   // MPa above the boiling point where the first bubbles come
    private const float LowestPressure = 0.1f;

    private readonly ReactorWaterSettings settings;

    public float Temperature { get; private set; } = GameRules.Heat.Surroundings;   // °C
    public float Pressure { get; private set; } = LowestPressure;                   // MPa
    public float Level { get; private set; } = 1f;                                  // 1 = full
    public float Boron { get; private set; }                                        // ppm
    public float Boiling { get; private set; }                                      // 0 to 1
    public float HeatOut { get; private set; }                                      // to the pipes, 1 = 100 %
    public bool IsReliefOpen { get; private set; }
    public bool IsHeating { get; private set; }     // the heaters are on and have something to do

    // What the player or the autopilot sets
    public bool HasHeaters { get; set; }
    public bool HasSpray { get; set; }
    public bool WantsRelief { get; set; }
    public float Feed { get; set; }       // 0 to 1, how far the valves are open
    public float BoronIn { get; set; }
    public float BoronOut { get; set; }

    public ReactorWater(ReactorWaterSettings settings) => this.settings = settings;

    public float LevelInMetres => Level * settings.Metres;
    public float OutletTemperature => Temperature - settings.OutletColder;
    public float WarmFrom => settings.GivesHeatFrom - 15f;
    public float WarmPressure => settings.NormalPressure - 1.5f;
    public bool IsWarm => Temperature > WarmFrom && Pressure > WarmPressure;   // warm enough to start

    // °C at which the water boils under this pressure
    public float BoilingPoint => 100f * Mathf.Pow(Pressure / 0.1f, 0.25f);
    private static float GetBoilingPressure(float temperature) => 0.1f * Mathf.Pow(Mathf.Max(temperature, 0f) / 100f, 4f);

    // How much of the core is under water
    public float CoreCover => Mathf.Clamp01(Mathf.InverseLerp(settings.CoreDryBelow * 0.5f, settings.CoreDryBelow, Level));

    public float BoronReactivity => -settings.BoronCosts * Boron / settings.MostBoron;

    // The heat it would like to give to the coolant. The pipes decide whether that works out.
    public float GetWantedHeat(float flow)
    {
        float warmth = Mathf.Max(0f, Temperature - settings.GivesHeatFrom) / (settings.Normal - settings.GivesHeatFrom);
        return Mathf.Min(warmth * flow / settings.NormalFlow, settings.MostHeatOut);
    }

    // heatIn comes from the core, and heatOut went into the coolant
    public void Tick(float deltaTime, float heatIn, float heatOut, float flow, float power, bool hasPower)
    {
        HeatOut = heatOut;
        float before = Temperature;
        MoveTemperature(deltaTime, heatIn, heatOut);
        MovePressure(deltaTime, Temperature - before, hasPower);
        WarmUp(deltaTime, flow);
        MoveLevel(deltaTime, heatIn, power);
        MoveBoron(deltaTime);
    }

    private void MoveTemperature(float deltaTime, float heatIn, float heatOut)
    {
        float cold = GameRules.Heat.Surroundings;
        float air = settings.LosesToAir * (Temperature - cold) / (settings.Normal - cold);
        Temperature += (heatIn - heatOut - air) * settings.WarmsUp * deltaTime;
    }

    // A cold reactor is warmed up by its heaters, and by the pumps that stir the water
    private void WarmUp(float deltaTime, float flow)
    {
        if (!IsHeating || Temperature >= settings.WarmStart) return;
        float warmth = settings.HeaterWarmth * Mathf.Lerp(0.3f, 1f, flow);
        Temperature = Mathf.Min(Temperature + warmth * deltaTime, settings.WarmStart);
    }

    private void MovePressure(float deltaTime, float warmer, bool hasPower)
    {
        IsHeating = HasHeaters && hasPower;
        Pressure += warmer * settings.PressurePerDegree * Mathf.InverseLerp(100f, settings.GivesHeatFrom, Temperature);
        Pressure -= settings.PressureLeak * deltaTime;
        if (IsHeating && Pressure < settings.NormalPressure)
            Pressure = Mathf.Min(Pressure + settings.HeaterPressure * deltaTime, settings.NormalPressure);
        if (HasSpray && hasPower) Pressure -= settings.SprayPressure * deltaTime;
        if (Level > 1.1f) Pressure += (Level - 1.1f) * 4f * deltaTime;   // no room left for the steam

        IsReliefOpen = WantsRelief || Pressure > settings.ReliefOpensAt;
        if (IsReliefOpen) Pressure -= settings.ReliefPressure * deltaTime;

        // Boiling water makes its own pressure
        float boilsAt = GetBoilingPressure(Temperature);
        Pressure = Mathf.Max(Pressure, boilsAt, LowestPressure);
        Boiling = Temperature < 100f ? 0f : Mathf.Clamp01(1f - (Pressure - boilsAt) / SteamRoom);
    }

    private void MoveLevel(float deltaTime, float heatIn, float power)
    {
        float lost = settings.UsesUp * power;
        if (IsReliefOpen) lost += settings.ReliefWater;
        lost += settings.UsesUp * 5f * Boiling * Mathf.Max(0f, heatIn);
        Level = Mathf.Max(0f, Level - lost * deltaTime);
    }

    private void MoveBoron(float deltaTime)
    {
        Boron += BoronIn * settings.BoronIn * deltaTime;
        Boron -= Boron * BoronOut * settings.BoronOut * deltaTime;
        Boron = Mathf.Clamp(Boron, 0f, settings.MostBoron);
    }

    // The coolant the feed valve wants to let in now
    public float GetWantedFeed(float deltaTime) =>
        Level >= 1.25f ? 0f : Feed * settings.FeedSpeed * settings.Holds * deltaTime;

    public void AddCoolant(float amount) => Level += amount / settings.Holds;

    // Only for a broken core
    public void CoolTo(float temperature, float degrees)
    {
        Temperature = Mathf.MoveTowards(Temperature, Mathf.Min(temperature, Temperature), degrees);
        Level = Mathf.MoveTowards(Level, Mathf.Max(1f, Level), degrees * 0.002f);
    }
}
