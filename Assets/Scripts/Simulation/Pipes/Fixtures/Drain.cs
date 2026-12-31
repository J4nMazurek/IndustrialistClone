// Gets rid of every fluid that comes in, until the player shuts it
public class Drain : Fixture
{
    public Drain(Build build) : base(build) { }

    public override int SettingCount => 2;
    public override bool IsClosed => Setting == 1;

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature) =>
        IsClosed ? 0 : amount;
}
