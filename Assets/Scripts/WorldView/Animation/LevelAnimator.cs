using UnityEngine;

// For batteries, silos and tanks: the Level clip goes from empty to full with what is in them.
public class LevelAnimator : BuildAnimator
{
    private float level;   // 0 to 1

    public LevelAnimator(Build build, ClipPlayer player, AnimationSettings settings) : base(build, player, settings) =>
        level = GetLevel();

    protected override void Move(float deltaTime, Weather weather)
    {
        level = Mathf.MoveTowards(level, GetLevel(), deltaTime * settings.LevelSpeed);
        ShowPart(clips.Level, level);
    }

    private float GetLevel() => build.Task?.Level ?? build.Stored / build.Definition.Power.Capacity;
}
