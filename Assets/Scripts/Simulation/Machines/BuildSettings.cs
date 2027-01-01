// What the player set on a building, so a copy works the same way. What logic set doesn't count, because the copy has none.
public readonly struct BuildSettings
{
    private readonly bool isOn;
    private readonly ResourceDefinition choice;
    private readonly int recipe;   // 0 = automatic
    private readonly int fixtureSetting;
    private readonly object taskSettings;

    public BuildSettings(Build build)
    {
        isOn = build.GetWithoutLogic(BuildSignals.On, build.IsOn ? 1f : 0f) > 0.5f;
        choice = build.WasSetBy(BuildSignals.Choice) == SetBy.Logic && build.Board.TryGetSignal(BuildSignals.Choice, out Signal signal)
            ? signal.ResourceWithoutLogic : build.Choice;
        recipe = UnityEngine.Mathf.RoundToInt(build.GetWithoutLogic(BuildSignals.Recipe, RecipeTexts.GetNumber(build.Definition, build.ChosenRecipe)));
        fixtureSetting = build.Fixture is HeatGate gate
            ? HeatGate.FindSetting(build.GetWithoutLogic(BuildSignals.Limit, gate.Limit))
            : build.GetWithoutLogic(BuildSignals.Open, build.Fixture is { IsClosed: true } ? 0f : 1f) > 0.5f ? 0 : 1;
        taskSettings = build.Task?.CopySettings();
    }

    // What is drawn on a circuit board or control panel has to be paid too
    public long Price => taskSettings is CircuitDesign design ? design.GetPrice() : 0;

    public void Apply(World world, Build build)
    {
        if (!isOn && build.CanSwitch && build.Board.TryGetSignal(BuildSignals.On, out Signal signal)) signal.Set(0f, SetBy.Hand);
        world.SetChoice(build, choice);
        if (recipe > 0 && build.Board.TryGetSignal(BuildSignals.Recipe, out Signal chosen)) chosen.Set(recipe, SetBy.Hand);
        world.SetFixture(build, fixtureSetting);
        if (taskSettings != null) build.Task?.PasteSettings(taskSettings);
    }
}
