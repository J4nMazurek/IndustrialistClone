using UnityEngine;

// For machines with a Cycle clip: one cycle is one job, however long the recipe takes.
// Without power it stands still halfway.
public class JobAnimator : BuildAnimator
{
    private const float LeastSpeed = 0.1f;       // so it always gets to the end of a job
    private const float AllowedDelay = 0.15f;    // seconds it may be behind before it hurries, a bit over one step of the world

    private float part;          // of the job, 0 to 1
    private float jobTime = 1f;  // seconds of the last recipe

    public override float JobPart => part;

    // Something that comes back with undo carries on where it was
    public JobAnimator(Build build, ClipPlayer player, AnimationSettings settings, BuildGlow glow)
        : base(build, player, settings, glow) => part = GetProgress();

    // The machine only moves on ten times a second, so this follows one step behind and smooths it out
    protected override void Move(float deltaTime, Weather weather)
    {
        if (build.ActiveRecipe != null) jobTime = build.ActiveRecipe.Duration;
        else if (build.Task != null) jobTime = build.Task.JobTime;

        float goal = GetProgress();
        bool isNextJob = goal < part;
        if (isNextJob) goal = 1f;   // finish this cycle first

        float secondsBehind = (goal - part) * jobTime;
        float speed = Mathf.Max(Speed, LeastSpeed) + Mathf.Clamp01(secondsBehind - AllowedDelay);
        part = Mathf.MoveTowards(part, goal, deltaTime * speed / jobTime);
        if (part >= 1f) part = 0f;
        ShowPart(clips.Cycle, part);
    }

    private float GetProgress() =>
        build.ActiveRecipe == null && build.Task != null ? build.Task.Progress : build.ProductionProgress;
}
