using UnityEngine;

// For the Sorter and the Warehouse: every way things can go has a clip of its own. Much more goes through than the
// clips can show, so each one stands for whichever way got the most since it was last shown.
public class WaysAnimator : BuildAnimator
{
    private const int None = -1;

    private readonly IHasWays task;
    private readonly AnimationClip[] ways;
    private readonly long[] shown;   // how much had gone each way when its clip last started
    private int way = None;
    private float time;              // seconds in the current clip

    public WaysAnimator(Build build, IHasWays task, ClipPlayer player, AnimationSettings settings, BuildGlow glow)
        : base(build, player, settings, glow)
    {
        this.task = task;
        ways = clips.Ways;
        shown = new long[ways.Length];
        for (int i = 0; i < shown.Length; i++) shown[i] = task.Passed[i];
    }

    protected override void Move(float deltaTime, Weather weather)
    {
        if (way == None) way = FindBusiest();
        if (way == None)
        {
            ShowPart(ways[0], 0f);   // all of them start and end like this
            return;
        }

        bool isStuck = build.NeedsPower && !build.HasPower;   // then it stands still halfway
        if (!isStuck) time += deltaTime * Speed;
        Show(ways[way], Mathf.Min(time, ways[way].length));
        if (time < ways[way].length) return;
        time = 0f;
        way = None;
    }

    // None if nothing went anywhere
    private int FindBusiest()
    {
        int busiest = None;
        long most = 0;
        for (int i = 0; i < ways.Length; i++)
        {
            long passed = task.Passed[i] - shown[i];
            if (passed <= most) continue;
            busiest = i;
            most = passed;
        }
        if (busiest != None) shown[busiest] = task.Passed[busiest];
        return busiest;
    }
}
