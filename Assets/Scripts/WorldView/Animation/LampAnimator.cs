// For the floodlights: only the lamps go on and off.
public class LampAnimator : BuildAnimator
{
    public LampAnimator(Build build, ClipPlayer player, AnimationSettings settings, BuildGlow glow)
        : base(build, player, settings, glow) { }

    protected override void Move(float deltaTime, Weather weather) => Show(clips.Idle, 0f);
}
