using UnityEngine;

// For machines with Start, Run and Stop clips, like turbines: they get up to speed, keep going and slow down.
// The clips only fit together at their ends, so it always finishes the one it's in.
public class RunningAnimator : BuildAnimator
{
    private enum Phase { Off, Starting, Running, Stopping }

    private readonly bool isWindTurbine;
    private Phase phase;
    private float time;       // seconds in the current clip
    private bool hasRun;      // before that it stands the way it was placed

    public RunningAnimator(Build build, ClipPlayer player, AnimationSettings settings) : base(build, player, settings) =>
        isWindTurbine = build.IsGenerator && build.Definition.Power.Source == PowerSource.Wind;

    protected override void Move(float deltaTime, Weather weather)
    {
        if (phase == Phase.Off && IsWorking) Enter(Phase.Starting);
        if (phase == Phase.Off)
        {
            if (hasRun) Show(clips.Stop, time);
            return;
        }

        hasRun = true;
        float strength = isWindTurbine ? weather.Wind : Speed;
        time += deltaTime * Mathf.Lerp(settings.SlowestTurning, 1f, strength);
        if (time >= GetClip().length) EndClip(deltaTime);
        Show(GetClip(), time);
    }

    private void EndClip(float deltaTime)
    {
        float length = GetClip().length;
        if (phase == Phase.Stopping)
        {
            phase = Phase.Off;
            time = length;
            return;
        }

        float extra = Mathf.Min(time - length, deltaTime);   // or it would stand still for part of a frame
        Enter(IsWorking ? Phase.Running : Phase.Stopping);
        time = extra;
    }

    private void Enter(Phase next)
    {
        phase = next;
        time = 0f;
    }

    private AnimationClip GetClip() => phase switch
    {
        Phase.Starting => clips.Start,
        Phase.Running => clips.Run,
        _ => clips.Stop
    };
}
