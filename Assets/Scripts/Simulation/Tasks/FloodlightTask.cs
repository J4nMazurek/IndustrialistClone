// Shines while it's dark and it has power. By day it uses none.
public class FloodlightTask : BuildTask
{
    private const float Slack = 0.05f;   // it goes off a bit later than on, so it doesn't flicker at the edge

    public bool IsDark { get; private set; }
    public AutoMode Mode { get; private set; } = AutoMode.ByItself;
    public bool WantsToShine => Mode == AutoMode.On || (Mode == AutoMode.ByItself && IsDark);
    public override bool CanSwitchOff => false;   // it has the Mode for that

    private readonly FloodlightTaskDefinition definition;

    public FloodlightTask(Build build, FloodlightTaskDefinition definition) : base(build) => this.definition = definition;

    public override BuildStatus Status
    {
        get
        {
            if (Mode == AutoMode.Off) return BuildStatus.Off;
            if (!WantsToShine) return BuildStatus.MissingInput;
            return LacksPower ? BuildStatus.NoPower : BuildStatus.Working;
        }
    }

    public override void AddTo(ControlBoard board)
    {
        board.AddOptions(BuildSignals.Mode, "Light", AutoModes.Names, () => (int)Mode, mode => Mode = (AutoMode)mode);
        board.AddOnOff("Shines", "Shines", () => Status == BuildStatus.Working);
    }

    public override object CopySettings() => (int)Build.GetWithoutLogic(BuildSignals.Mode, (int)Mode);
    public override void PasteSettings(object settings) => Mode = (AutoMode)settings;

    public override void Tick(float deltaTime) =>
        IsDark = World != null && World.Weather.Sun < definition.OnBelow + (IsDark ? Slack : 0f);
}
