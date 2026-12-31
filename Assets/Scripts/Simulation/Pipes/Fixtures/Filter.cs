// Only lets through what the player picked for it (Build.Choice). Without a choice nothing gets through.
public class Filter : Fixture
{
    public Filter(Build build) : base(build) { }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) =>
        resource == Build.Choice ? Spread(0, resource, amount, temperature) : 0;
}
