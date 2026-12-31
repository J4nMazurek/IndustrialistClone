// Gets rid of every fluid that comes in, until the player shuts it. Some of them pollute the air.
public class Drain : Fixture
{
    public Drain(Build build) : base(build) { }

    public override int SettingCount => 2;
    public override bool IsClosed => Setting == 1;

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (IsClosed) return 0;
        Build.World?.Air.Dump(resource, amount);
        return amount;
    }
}
