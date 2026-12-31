using UnityEngine;

// The nuclear side of a reactor: how the power goes up and down, the heat of the fuel, and xenon.
// All powers and amounts are parts of what is normal at 100 %.
public class ReactorCore
{
    private const float MostReactivity = 0.9f;     // $, or the power would explode within one step
    private const float LongestPeriod = 999f;      // seconds, slower than this counts as steady

    private readonly ReactorCoreSettings settings;

    private float delayed;   // neutrons that come later. They are what makes a reactor slow enough to control.
    private float iodine;    // turns into xenon

    public float Power { get; private set; }             // of the chain reaction
    public float LateHeat { get; private set; }          // goes on after a stop
    public float Heat => Power * (1f - settings.LateHeat) + LateHeat;
    public float Reactivity { get; private set; }        // $
    public float Growth { get; private set; }            // how fast the power grows, per second. 0 = steady
    public float Period { get; private set; } = LongestPeriod;   // seconds to grow about 2.7 times, negative = goes down
    public float Xenon { get; private set; }
    public float FuelTemperature { get; private set; } = GameRules.Heat.Surroundings;   // °C, the average
    public float HottestFuel { get; private set; } = GameRules.Heat.Surroundings;       // °C, the worst spot
    public float HeatToWater { get; private set; }

    public bool IsSteady => Mathf.Abs(Period) >= LongestPeriod;

    public ReactorCore(ReactorCoreSettings settings) => this.settings = settings;

    // given is what the rods, the fuel and the boric acid do together. cooling is how well the water takes the
    // heat from the fuel, 1 = as it should.
    public void Tick(float deltaTime, float given, float water, float normalWater, float boiling, float cooling, float hotSpot)
    {
        float cold = GameRules.Heat.Surroundings;
        float normalFuel = normalWater + settings.FuelAboveWater;
        Reactivity = given - settings.ShutdownMargin
            - settings.HotFuelCosts * (FuelTemperature - cold) / (normalFuel - cold)
            - settings.HotWaterCosts * (water - cold) / (normalWater - cold)
            - settings.BoilingCosts * boiling
            - settings.XenonCosts * Xenon;

        MovePower(deltaTime, Mathf.Min(Reactivity, MostReactivity));
        MoveXenon(deltaTime);
        LateHeat += (Power * settings.LateHeat - LateHeat) * deltaTime / settings.LateHeatTime;

        float difference = (FuelTemperature - water) / settings.FuelAboveWater;
        HeatToWater = cooling * difference;
        FuelTemperature += settings.FuelAboveWater * (Heat - HeatToWater) * deltaTime / settings.FuelTime;
        HottestFuel = water + (FuelTemperature - water) * hotSpot;
    }

    // The quick neutrons follow at once, the late ones set the pace
    private void MovePower(float deltaTime, float reactivity)
    {
        float before = Power;
        Power = (delayed + settings.Source) / (1f - reactivity);
        delayed += settings.Quickness * (Power - delayed) * deltaTime;
        if (before <= 0f) return;

        // Smoothed, because every little move of the rods gives a kick
        float growth = Mathf.Log(Power / before) / deltaTime;
        Growth = Mathf.Lerp(Growth, growth, deltaTime);
        Period = Mathf.Abs(Growth) < 1f / LongestPeriod ? LongestPeriod : 1f / Growth;
    }

    private void MoveXenon(float deltaTime)
    {
        float goes = 1f / settings.XenonGoesIn;
        float burns = goes * settings.XenonBurns;
        Xenon += (iodine * (goes + burns) - Xenon * (goes + burns * Power)) * deltaTime;   // 1 after a while at 100 %
        iodine += (Power - iodine) * deltaTime / settings.XenonComesIn;
    }

    // Only for a broken core
    public void CoolTo(float temperature, float degrees) =>
        FuelTemperature = Mathf.MoveTowards(FuelTemperature, Mathf.Min(temperature, FuelTemperature), degrees);
}
