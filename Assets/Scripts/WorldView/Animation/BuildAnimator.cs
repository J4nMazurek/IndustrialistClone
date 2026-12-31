using UnityEngine;

// Moves the model of one building along with what the building does. It only looks at the Build and never changes it.
// There is one class for every way to move: jobs, running, a level, a depot, a siren and so on.
public abstract class BuildAnimator
{
    protected readonly Build build;
    protected readonly BuildClips clips;
    protected readonly AnimationSettings settings;
    private readonly ClipPlayer player;   // null if it moves without clips
    private readonly BuildGlow glow;   // null if the clips already switch its lamps

    private float idleTime;            // seconds since it last worked

    // For the smoke and sparks. A short pause between two jobs still counts as working.
    public bool IsWorking => idleTime < settings.OffDelay;
    public virtual float Speed => build.Speed * (build.Task?.JobSpeed ?? 1f);   // with too little power it is slower
    public virtual float JobPart => 0f;                          // 0 to 1, how far the current job is

    protected BuildAnimator(Build build, ClipPlayer player, AnimationSettings settings, BuildGlow glow = null)
    {
        this.build = build;
        this.player = player;
        this.settings = settings;
        this.glow = glow;
        clips = build.Definition.Clips;
        idleTime = settings.OffDelay;
    }

    public void Update(float deltaTime, Weather weather)
    {
        idleTime = IsOn() ? 0f : idleTime + deltaTime;
        glow?.Set(IsWorking);
        Move(deltaTime, weather);
    }

    public void Destroy() => player?.Destroy();

    protected abstract void Move(float deltaTime, Weather weather);

    protected virtual bool IsOn()
    {
        if (build.Fixture != null) return build.Fixture.Flow > 0f;
        bool isOnlyGenerator = build.IsGenerator && build.ActiveRecipe == null;
        if (!isOnlyGenerator && (build.ActiveRecipe != null || build.Task != null)) return build.GetStatus(out _) == BuildStatus.Working;
        return build.IsGenerator ? build.PowerMade > 0f : build.SendsPower;
    }

    protected void Show(AnimationClip clip, float seconds) => player.Show(clip, seconds);

    // part goes from 0 to 1
    protected void ShowPart(AnimationClip clip, float part) => player.Show(clip, part * clip.length);
}
