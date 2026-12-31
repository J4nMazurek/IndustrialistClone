// What the player set on a building, so a copy works the same way
public readonly struct BuildSettings
{
    private readonly bool isOn;
    private readonly ResourceDefinition choice;
    private readonly object taskSettings;

    public BuildSettings(Build build)
    {
        isOn = build.IsOn;
        choice = build.Choice;
        taskSettings = build.Task?.CopySettings();
    }

    public void Apply(Build build)
    {
        build.IsOn = isOn;
        build.Choice = choice;
        if (taskSettings != null) build.Task?.PasteSettings(taskSettings);
    }
}
