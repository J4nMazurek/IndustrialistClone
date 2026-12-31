using UnityEngine;

// For depots: the Fill clip follows the load, then the vehicle leaves and comes back with clips of their own.
public class DepotAnimator : BuildAnimator
{
    private const float AllowedDelay = 0.15f;   // seconds it may be behind before it hurries, a bit over one step of the world

    private readonly DepotTask task;
    private DepotPhase phase;
    private float part;    // of the phase, 0 to 1
    private float level;   // of the load that is shown, 0 to 1

    // The exhaust only smokes while it drives. For the effects, 0 = parked and 1 = driving.
    public override float JobPart => phase is DepotPhase.Leaving or DepotPhase.Returning ? 1f : 0f;

    // One that comes back with undo carries on where it was
    public DepotAnimator(Build build, DepotTask task, ClipPlayer player, AnimationSettings settings)
        : base(build, player, settings)
    {
        this.task = task;
        phase = task.Phase;
        part = task.Progress;
        level = task.Level;
    }

    protected override void Move(float deltaTime, Weather weather)
    {
        if (phase == DepotPhase.Loading) level = Mathf.MoveTowards(level, task.Level, deltaTime * settings.LevelSpeed);
        else part = Mathf.MoveTowards(part, GetGoal(), GetStep(deltaTime));

        bool isDone = phase == DepotPhase.Loading || part >= 1f;   // it always finishes the clip it's in
        if (phase != task.Phase && isDone)
        {
            phase = task.Phase;
            part = 0f;
            level = 0f;
        }
        ShowPhase();
    }

    private float GetGoal() => phase == task.Phase ? task.Progress : 1f;

    // The world only moves on ten times a second, so this follows one step behind and smooths it out
    private float GetStep(float deltaTime)
    {
        float length = Mathf.Max(GetLength(), 0.01f);
        float secondsBehind = (GetGoal() - part) * length;
        return deltaTime * (1f + Mathf.Clamp01(secondsBehind - AllowedDelay)) / length;
    }

    private float GetLength() => phase switch
    {
        DepotPhase.Leaving => task.Definition.LeaveTime,
        DepotPhase.Returning => task.Definition.ReturnTime,
        _ => task.Definition.AwayTime
    };

    private void ShowPhase()
    {
        switch (phase)
        {
            case DepotPhase.Loading: ShowPart(clips.Fill, level); break;
            case DepotPhase.Leaving: ShowPart(clips.Leave, part); break;
            case DepotPhase.Away: ShowPart(clips.Leave, 1f); break;
            case DepotPhase.Returning: ShowPart(clips.Return, part); break;
        }
    }
}
