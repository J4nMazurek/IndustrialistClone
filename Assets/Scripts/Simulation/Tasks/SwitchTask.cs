// Turns the power of a whole line on and off with a click or the interact key. The rule is on PowerNode: a building
// that is switched off gives and takes nothing.
public class SwitchTask : BuildTask
{
    public SwitchTask(Build build) : base(build) { }

    // Logic uses the signal "On" that every machine has
    public override void AddTo(ControlBoard board)
    {
        board.Add("Switch", new ControlBoard.Control
        {
            OnlyByHand = true, Label = Build.Definition.Title, Get = () => Build.IsOn ? 1f : 0f, Set = value => Turn(value > 0.5f),
            GetText = () => Build.IsOn ? "On" : "Off"
        });
        board.AddLamp("Out", () => new ControlBoard.Lamp(Build.IsOn ? LampColor.Green : LampColor.Red));
    }

    public override BuildStatus Status => BuildStatus.Working;   // closed, also without power. Moves the blades.

    public override string InteractText => Build.IsOn ? "Switch it off" : "Switch it on";

    public override void Tick(float deltaTime) { }

    public override void Interact() => Turn(!Build.IsOn);

    private void Turn(bool isOn)
    {
        if (Build.Board.TryGetSignal(BuildSignals.On, out Signal signal)) signal.Set(isOn ? 1f : 0f, SetBy.Hand);
    }
}
