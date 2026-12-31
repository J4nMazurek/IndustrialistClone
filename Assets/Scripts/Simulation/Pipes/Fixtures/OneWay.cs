// Lets everything through, but never back. The flow meter is one too: it only counts, and every fixture does that.
public class OneWay : Fixture
{
    public OneWay(Build build) : base(build) { }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) =>
        Spread(0, resource, amount, temperature);
}
