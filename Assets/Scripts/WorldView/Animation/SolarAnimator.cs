using UnityEngine;

// For solar panels: the Day clip follows the sun from sunrise to sunset, and goes back at night.
public class SolarAnimator : BuildAnimator
{
    private const int Groups = 16;   // of panels that take their steps at different moments

    private float position;          // 0 = sunrise, 1 = sunset

    public SolarAnimator(Build build, ClipPlayer player, AnimationSettings settings) : base(build, player, settings) { }

    protected override void Move(float deltaTime, Weather weather)
    {
        float goal = GetNearestStep(weather.Clock.SunPath);
        position = Mathf.MoveTowards(position, goal, deltaTime / settings.SolarTurnTime);
        ShowPart(clips.Day, position);
    }

    // Following it in small steps costs nothing in between. Not all panels take a step in the same frame.
    private float GetNearestStep(float sunPath)
    {
        float offset = build.InstanceID % Groups / (float)Groups;
        float step = Mathf.Floor(sunPath * settings.SolarSteps + offset) - offset;
        return Mathf.Clamp01(step / settings.SolarSteps);
    }
}
