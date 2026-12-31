// For buildings without clips that do have smoke or light: it only says when they work.
// The parts of the Nuclear Reactor are moved by OperatedModel.
public class StillAnimator : BuildAnimator
{
    public StillAnimator(Build build, AnimationSettings settings) : base(build, null, settings) { }

    protected override void Move(float deltaTime, Weather weather) { }
}
