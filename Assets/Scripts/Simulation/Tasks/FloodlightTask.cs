// Shines while it's dark and it has power. By day it uses none.
public class FloodlightTask : BuildTask
{
    private const float Slack = 0.05f;   // it goes off a bit later than on, so it doesn't flicker at the edge

    public bool IsDark { get; private set; }

    private readonly FloodlightTaskDefinition definition;

    public FloodlightTask(Build build, FloodlightTaskDefinition definition) : base(build) => this.definition = definition;

    public override BuildStatus Status
    {
        get
        {
            if (!IsDark) return BuildStatus.MissingInput;
            return LacksPower ? BuildStatus.NoPower : BuildStatus.Working;
        }
    }

    public override void Tick(float deltaTime) =>
        IsDark = World != null && World.Weather.Sun < definition.OnBelow + (IsDark ? Slack : 0f);
}
