using UnityEngine;

// The part of a building that makes power. It never switches off: what nobody uses or stores is lost.
public class Generator
{
    public float Made { get; private set; }   // kW, over the last second if it runs on a recipe
    public float Lost { get; private set; }   // kW nobody could use or store, over the last second

    private readonly PowerDefinition power;
    private readonly Average madeLately = new();
    private readonly Average lostLately = new();
    private float crankTime;   // seconds a hand crank keeps turning

    public Generator(PowerDefinition power) => this.power = power;

    public void Crank() => crankTime = GameRules.Power.CrankTime;

    // While it is switched off. What is still in it can be used.
    public void Rest() => Made = Lost = 0f;

    // Makes power for one step. Takes the kJ that are in it, and returns how many there are afterwards.
    public double Run(double stored, bool hasWorked, Weather weather, float deltaTime)
    {
        float made = power.Kilowatts * GetStrength(hasWorked, weather);
        crankTime -= deltaTime;

        // What doesn't fit in it anymore is lost
        float most = power.Kilowatts * GameRules.Power.GeneratorHolds;
        float lost = Mathf.Max(0f, (float)(stored + made * deltaTime - most));

        madeLately.Add(made);
        lostLately.Add(lost / deltaTime);
        bool isBursty = power.Source == PowerSource.Recipe;   // steam doesn't arrive evenly
        Made = isBursty ? madeLately.Value : made;
        Lost = lostLately.Value;

        return stored + (made * deltaTime - lost);
    }

    // The part of its power it makes right now, 0 to 1. Without weather it is a perfect day.
    private float GetStrength(bool hasWorked, Weather weather) => power.Source switch
    {
        PowerSource.Sun => weather?.Sun ?? 1f,
        PowerSource.Wind => weather?.Wind ?? 1f,
        PowerSource.Hand => crankTime > 0f ? 1f : 0f,
        PowerSource.Nothing => 1f,
        _ => hasWorked ? 1f : 0f
    };

    // Of the steps in the last second
    private class Average
    {
        private float[] steps = new float[GameRules.Steps.PerSecond];
        private int latest;

        public void Add(float value)
        {
            // The number of steps can be changed in the Inspector while playing
            if (steps.Length != GameRules.Steps.PerSecond) steps = new float[GameRules.Steps.PerSecond];
            latest = (latest + 1) % steps.Length;
            steps[latest] = value;
        }

        public float Value
        {
            get
            {
                float sum = 0f;
                foreach (float step in steps) sum += step;
                return sum / steps.Length;
            }
        }
    }
}
