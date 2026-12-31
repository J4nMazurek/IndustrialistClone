// Fluid that is hot enough goes straight on, and what is still too cold goes to the sides.
// The player picks the temperature by clicking it.
public class HeatGate : Fixture
{
    public HeatGate(Build build) : base(build) { }

    public override int SettingCount => GameRules.Pipes.GateTemperatures.Length;

    public float Limit => GameRules.Pipes.GateTemperatures[Setting % SettingCount];

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) =>
        temperature >= Limit
            ? Outputs[0].Put(resource, amount, temperature)
            : Spread(1, resource, amount, temperature);
}
