// Fluid that is hot enough goes straight on, and what is still too cold goes to the sides.
// The player picks the temperature by clicking it.
public class HeatGate : Fixture
{
    public HeatGate(Build build) : base(build) { }

    public override int SettingCount => GameRules.Pipes.GateTemperatures.Length;

    public float Limit => GameRules.Pipes.GateTemperatures[Setting % SettingCount];

    // The one of its temperatures that is closest
    public static int FindSetting(float degrees)
    {
        float[] all = GameRules.Pipes.GateTemperatures;
        int best = 0;
        for (int i = 1; i < all.Length; i++)
            if (System.Math.Abs(all[i] - degrees) < System.Math.Abs(all[best] - degrees)) best = i;
        return best;
    }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) =>
        temperature >= Limit
            ? Outputs[0].Put(resource, amount, temperature)
            : Spread(1, resource, amount, temperature);
}
