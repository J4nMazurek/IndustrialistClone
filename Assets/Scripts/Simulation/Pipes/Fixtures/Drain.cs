// Lets every fluid that comes in run into the ground, until the player shuts it. Many of them poison it, and the air with it.
public class Drain : Fixture
{
    private ResourceDefinition fluid;   // what came in last

    public Drain(Build build) : base(build) { }

    public override int SettingCount => 2;
    public override bool IsClosed => Setting == 1;

    // How much it pollutes now, as % like the Pollution of a machine
    public float Dirt => fluid == null || IsClosed ? 0f : Air.ToMachine(Air.GetDirt(fluid, Flow));

    protected override int Pass(int nodeIndex, ResourceDefinition resource, int amount, float temperature)
    {
        if (IsClosed) return 0;
        fluid = resource;
        Build.World?.Air.Dump(Air.GetDirt(resource, amount));
        return amount;
    }
}
