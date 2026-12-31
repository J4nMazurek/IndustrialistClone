using System.Collections.Generic;

// Shares everything evenly over the lines behind it. What a slow line can't take goes to the others.
public class Splitter : Fixture
{
    // Every resource takes its own turns. Otherwise coal and iron that come one by one would each get a side.
    private readonly Dictionary<ResourceDefinition, int> turns = new();

    public Splitter(Build build) : base(build) { }

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        Turn = turns.GetValueOrDefault(resource);
        int passed = Spread(0, resource, amount, temperature);
        turns[resource] = Turn;
        return passed;
    }
}
