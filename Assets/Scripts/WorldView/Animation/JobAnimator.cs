using UnityEngine;

// For machines with a Cycle clip: one cycle is one job, however long the recipe takes.
// Without power it stands still halfway. A cycle that has started is always finished, also when the next job is another
// recipe with a clip of its own.
public class JobAnimator : BuildAnimator
{
    private const float LeastSpeed = 0.1f;       // so it always gets to the end of a job
    private const float AllowedDelay = 0.15f;    // seconds it may be behind before it hurries, a bit over one step of the world

    private float part;          // of the job, 0 to 1
    private float jobTime = 1f;  // seconds of the job it shows
    private bool isGoingBack;    // the machine undoes a part of its job
    private RecipeDefinition recipe;   // that it shows, stays when the machine has nothing to do

    public override float JobPart => part;

    // Something that comes back with undo carries on where it was
    public JobAnimator(Build build, ClipPlayer player, AnimationSettings settings, BuildGlow glow)
        : base(build, player, settings, glow)
    {
        part = GetProgress();
        TakeRecipe();
    }

    // The machine only moves on ten times a second, so this follows one step behind and smooths it out
    protected override void Move(float deltaTime, Weather weather)
    {
        if (part <= 0f) TakeRecipe();
        float goal = GetProgress();
        bool isOtherRecipe = build.ActiveRecipe != null && build.ActiveRecipe != recipe;
        isGoingBack = goal < part && (isGoingBack || build.Task?.JobSpeed < 0f);
        bool isNextJob = (goal < part && !isGoingBack) || isOtherRecipe;
        if (isNextJob) goal = 1f;   // finish this cycle first

        float secondsBehind = Mathf.Abs(goal - part) * jobTime;
        float speed = Mathf.Max(Mathf.Abs(Speed), LeastSpeed) + Mathf.Clamp01(secondsBehind - AllowedDelay);
        part = Mathf.MoveTowards(part, goal, deltaTime * speed / jobTime);
        if (part >= 1f)
        {
            part = 0f;
            TakeRecipe();
        }
        ShowPart(clips.GetCycle(recipe), part);
    }

    private void TakeRecipe()
    {
        if (build.ActiveRecipe != null)
        {
            recipe = build.ActiveRecipe;
            jobTime = recipe.Duration;
        }
        else if (build.Task != null) jobTime = build.Task.JobTime;
    }

    private float GetProgress() =>
        build.ActiveRecipe == null && build.Task != null ? build.Task.Progress : build.ProductionProgress;
}
