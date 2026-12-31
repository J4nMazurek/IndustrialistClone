// What the player set on a building, so a copy works the same way. What logic set doesn't count, because the copy has none.
public readonly struct BuildSettings
{
    private readonly bool isOn;
    private readonly ResourceDefinition choice;
    private readonly int fixtureSetting;
    private readonly object taskSettings;

    public BuildSettings(Build build)
    {
        isOn = build.GetWithoutLogic(BuildSignals.On, build.IsOn ? 1f : 0f) > 0.5f;
        choice = build.WasSetBy(BuildSignals.Choice) == SetBy.Logic && build.Board.TryGetSignal(BuildSignals.Choice, out Signal signal)
            ? signal.ResourceWithoutLogic : build.Choice;
        fixtureSetting = build.Fixture is HeatGate gate
            ? HeatGate.FindSetting(build.GetWithoutLogic(BuildSignals.Limit, gate.Limit))
            : build.GetWithoutLogic(BuildSignals.Open, build.Fixture is { IsClosed: true } ? 0f : 1f) > 0.5f ? 0 : 1;
        taskSettings = build.Task?.CopySettings();
    }

    public void Apply(World world, Build build)
    {
        if (!isOn && build.CanSwitch && build.Board.TryGetSignal(BuildSignals.On, out Signal signal)) signal.Set(0f, SetBy.Hand);
        world.SetChoice(build, choice);
        world.SetFixture(build, fixtureSetting);
        if (taskSettings != null) build.Task?.PasteSettings(taskSettings);
    }
}
