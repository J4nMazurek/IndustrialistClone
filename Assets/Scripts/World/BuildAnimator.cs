using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Moves the model of one building along with what the building does. It only looks at the Build and never changes it.
public class BuildAnimator
{
    private enum Phase { Off, Starting, Running, Stopping }

    private const float OffDelay = 1.5f;     // seconds without work before it slows down, because steam comes in bursts
    private const float Slowest = 0.35f; // speed of a wind turbine without any wind
    private const float LevelSpeed = 0.5f;   // how much of a battery's bar can change per second
    private const float DayTime = 8f;        // seconds a solar panel would take from sunrise to sunset
    private const float Noon = 0.5f;

    private readonly Build build;
    private readonly BuildClips clips;
    private readonly Animator animator;
    private readonly PlayableGraph graph;
    private readonly AnimationPlayableOutput output;

    private AnimationClip clip;              // the one that shows now
    private AnimationClipPlayable playable;
    private double shownTime = -1;
    private int stillFrames;

    private Phase phase;
    private float time;      // in seconds for Start, Run and Stop, otherwise 0 to 1
    private float offTime = OffDelay;
    private float jobTime = 1f;   // seconds of the last recipe

    // Null if it has nothing to show yet, like the storage and depots
    public static BuildAnimator Create(Build build, GameObject model)
    {
        BuildClips clips = build.Definition.Clips;
        bool moves = clips.CanRun || clips.Day != null ||
            clips.Level != null && build.Definition.Power.Role == PowerRole.Battery ||
            clips.Cycle != null && (build.Definition.Recipes.Length > 0 || build.IsGenerator);
        return moves ? new BuildAnimator(build, clips, model) : null;
    }

    private BuildAnimator(Build build, BuildClips clips, GameObject model)
    {
        this.build = build;
        this.clips = clips;

        if (!model.TryGetComponent(out animator)) animator = model.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;
        graph = PlayableGraph.Create(model.name);
        output = AnimationPlayableOutput.Create(graph, "Model", animator);

        // Something that comes back with undo carries on where it was
        if (!clips.CanRun) time = clips.Level != null ? GetLevel() : build.ProductionProgress;
    }

    public void Destroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    // Call it every frame
    public void Update(float deltaTime, Weather weather)
    {
        if (clips.CanRun) UpdateRunning(deltaTime, weather);
        else if (clips.Day != null) ShowPart(clips.Day, Mathf.MoveTowards(time, Noon, deltaTime / DayTime));
        else if (clips.Level != null) ShowPart(clips.Level, Mathf.MoveTowards(time, GetLevel(), deltaTime * LevelSpeed));
        else if (build.ActiveRecipe == null && build.IsGenerator) UpdateCrank(deltaTime);
        else UpdateJob(deltaTime);
    }

    private float GetLevel() => build.Stored / build.Definition.Power.Capacity;

    // A crank stops wherever the player lets go of it
    private void UpdateCrank(float deltaTime)
    {
        float turned = IsOn() ? deltaTime / clips.Cycle.length : 0f;
        ShowPart(clips.Cycle, Mathf.Repeat(time + turned, 1f));
    }

    // One cycle is one job. It follows the machine one step behind, because the machine only moves ten times a second.
    // Without power it stands still halfway.
    private void UpdateJob(float deltaTime)
    {
        if (build.ActiveRecipe != null) jobTime = build.ActiveRecipe.Duration;

        float goal = build.ProductionProgress;
        if (goal < time) goal = 1f;   // the machine is done already, so finish this cycle first

        float behind = (goal - time) * jobTime;
        float speed = Mathf.Max(GetSpeed(), 0.1f) + Mathf.Clamp01(behind - 0.15f);
        float next = Mathf.MoveTowards(time, goal, deltaTime * speed / jobTime);
        ShowPart(clips.Cycle, next >= 1f ? 0f : next);
    }

    // Start, Run and Stop only fit together at their ends, so it always finishes the one it's in
    private void UpdateRunning(float deltaTime, Weather weather)
    {
        offTime = IsOn() ? 0f : offTime + deltaTime;
        bool isOn = offTime < OffDelay;

        if (phase == Phase.Off)
        {
            if (!isOn)
            {
                if (clip != null) Show(clip, time);
                return;
            }
            Enter(Phase.Starting);
        }

        AnimationClip current = GetClip();
        bool isWind = build.IsGenerator && build.Definition.Power.Source == PowerSource.Wind;
        time += deltaTime * Mathf.Lerp(Slowest, 1f, isWind ? weather.Wind : GetSpeed());

        if (time >= current.length)
        {
            if (phase == Phase.Stopping)
            {
                phase = Phase.Off;
                time = current.length;
                Show(current, time);
                return;
            }

            float extra = Mathf.Min(time - current.length, deltaTime);
            Enter(isOn ? Phase.Running : Phase.Stopping);
            time = extra;
        }
        Show(GetClip(), time);
    }

    private void Enter(Phase next)
    {
        phase = next;
        time = 0f;
    }

    private float GetSpeed() => build.NeedsPower ? build.Speed : 1f;

    private AnimationClip GetClip() => phase switch
    {
        Phase.Starting => clips.Start,
        Phase.Running => clips.Run,
        _ => clips.Stop
    };

    private bool IsOn()
    {
        if (build.ActiveRecipe != null) return build.GetStatus(out _) == BuildStatus.Working;
        return build.IsGenerator ? build.PowerMade > 0f : build.PowerPassed > 0f;
    }

    private void ShowPart(AnimationClip shown, float part)
    {
        time = part;
        Show(shown, part * shown.length);
    }

    private void Show(AnimationClip shown, double seconds)
    {
        if (shown == clip && seconds == shownTime)
        {
            // Standing still costs nothing. Before that it gets a moment to reach this pose, also when it isn't in view.
            if (stillFrames > 2) return;
            if (stillFrames == 0) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (++stillFrames > 2) graph.Stop();
            return;
        }

        if (shown != clip)
        {
            clip = shown;
            if (playable.IsValid()) playable.Destroy();
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetSpeed(0);   // the time is set here instead
            output.SetSourcePlayable(playable);
        }

        shownTime = seconds;
        playable.SetTime(seconds);
        stillFrames = 0;
        animator.cullingMode = AnimatorCullingMode.CullCompletely;
        if (!graph.IsPlaying()) graph.Play();
    }
}
