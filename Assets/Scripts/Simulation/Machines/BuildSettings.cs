// What the player set on a building, so a copy works the same way
public readonly struct BuildSettings
{
    private readonly ResourceDefinition choice;
    private readonly int fixtureSetting;

    public BuildSettings(Build build)
    {
        choice = build.Choice;
        fixtureSetting = build.Fixture?.Setting ?? 0;
    }

    public void Apply(World world, Build build)
    {
        world.SetChoice(build, choice);
        world.SetFixture(build, fixtureSetting);
    }
}
