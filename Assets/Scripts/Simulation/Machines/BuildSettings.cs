// What the player set on a building, so a copy works the same way
public readonly struct BuildSettings
{
    private readonly bool isOn;
    private readonly ResourceDefinition choice;
    private readonly int fixtureSetting;
    private readonly object taskSettings;

    public BuildSettings(Build build)
    {
        isOn = build.IsOn;
        choice = build.Choice;
        fixtureSetting = build.Fixture?.Setting ?? 0;
        taskSettings = build.Task?.CopySettings();
    }

    public void Apply(World world, Build build)
    {
        build.IsOn = isOn;
        world.SetChoice(build, choice);
        world.SetFixture(build, fixtureSetting);
        if (taskSettings != null) build.Task?.PasteSettings(taskSettings);
    }
}
