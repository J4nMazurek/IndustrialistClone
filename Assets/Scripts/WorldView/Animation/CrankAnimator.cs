using UnityEngine;

// For the hand crank: it turns while somebody turns it, and stops wherever they let go.
public class CrankAnimator : BuildAnimator
{
    private float turn;   // 0 to 1

    public CrankAnimator(Build build, ClipPlayer player, AnimationSettings settings, BuildGlow glow)
        : base(build, player, settings, glow) { }

    protected override void Move(float deltaTime, Weather weather)
    {
        if (IsOn()) turn = Mathf.Repeat(turn + deltaTime / clips.Cycle.length, 1f);
        ShowPart(clips.Cycle, turn);
    }
}
