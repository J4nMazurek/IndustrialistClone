using UnityEngine;

// For the siren: it turns and flashes for as long as it sounds, and finishes its turn before it stops.
public class AlarmAnimator : BuildAnimator
{
    private const int FlashesPerTurn = 6;   // in the clip, so the light on the ground flashes along

    private readonly AlarmTask task;
    private float time;   // seconds in the clip

    public override float Speed => 1f;   // also on its own reserve
    public override float JobPart => Mathf.Repeat(time / clips.CycleAlarm.length * FlashesPerTurn, 1f);

    public AlarmAnimator(Build build, AlarmTask task, ClipPlayer player, AnimationSettings settings)
        : base(build, player, settings) => this.task = task;

    protected override bool IsOn() => task.IsSounding;

    protected override void Move(float deltaTime, Weather weather)
    {
        if (task.IsSounding || time > 0f) time += deltaTime;
        if (time >= clips.CycleAlarm.length) time = task.IsSounding ? time - clips.CycleAlarm.length : 0f;
        Show(clips.CycleAlarm, time);
    }
}
