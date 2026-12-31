// Everything goes straight on. Only what doesn't fit there goes to the sides.
public class Overflow : Fixture
{
    public Overflow(Build build) : base(build) { }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        int straight = Outputs[0].Put(resource, amount, temperature);
        return straight + Spread(1, resource, amount - straight, temperature);
    }
}
