// Turns the power of a whole line on and off with a click or the interact key. The rule is on PowerNode: a building
// that is switched off gives and takes nothing.
public class SwitchTask : BuildTask
{
    public SwitchTask(Build build) : base(build) { }

    public override void AddTo(ControlBoard board) =>
        board.AddSwitch("Switch", Build.Definition.Title, () => Build.IsOn, value => Build.IsOn = value);

    public override BuildStatus Status => BuildStatus.Working;   // closed, also without power. Moves the blades.

    public override string InteractText => Build.IsOn ? "Switch it off" : "Switch it on";

    public override void Tick(float deltaTime) { }

    public override void Interact() => Build.IsOn = !Build.IsOn;
}
