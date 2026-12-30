using UnityEngine;

// For batteries: the Level clip goes from empty to full with their charge.
public class BatteryAnimator : BuildAnimator
{
    private float level;   // 0 to 1

    public BatteryAnimator(Build build, ClipPlayer player, AnimationSettings settings) : base(build, player, settings) =>
        level = GetCharge();

    protected override void Move(float deltaTime, Weather weather)
    {
        level = Mathf.MoveTowards(level, GetCharge(), deltaTime * settings.BatterySpeed);
        ShowPart(clips.Level, level);
    }

    private float GetCharge() => build.Stored / build.Definition.Power.Capacity;
}
