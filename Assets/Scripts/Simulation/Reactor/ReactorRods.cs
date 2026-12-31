using UnityEngine;

// The control rods of a reactor, in four groups. Further out means more power.
// They move slowly to where they should be, but drop in at once at an emergency stop.
public class ReactorRods
{
    public const int Groups = 4;

    private readonly ReactorRodSettings settings;
    private readonly float[] positions = new float[Groups];   // 0 = all the way in, 1 = all the way out
    private readonly float[] targets = new float[Groups];
    private readonly bool[] chosen = { true, true, true, true };

    public float Target { get; private set; }     // where the slider is
    public bool IsDropping { get; private set; }
    public bool CanGoOut { get; set; } = true;    // or they only go in
    public bool AreHeld => !CanGoOut && AreMoving && !IsDropping;

    public ReactorRods(ReactorRodSettings settings) => this.settings = settings;

    public float GetPosition(int group) => positions[group];
    public float GetTarget(int group) => targets[group];
    public bool IsChosen(int group) => chosen[group];
    public void Choose(int group, bool isChosen) => chosen[group] = isChosen;

    // How far out something is, the way real plants count it
    public int ToSteps(float part) => Mathf.RoundToInt(part * settings.Steps);

    public float Average => (positions[0] + positions[1] + positions[2] + positions[3]) / Groups;
    public bool AreIn => Mathf.Max(positions) < 0.001f;
    public bool AreMoving
    {
        get
        {
            for (int i = 0; i < Groups; i++)
                if (!Mathf.Approximately(positions[i], targets[i])) return true;
            return false;
        }
    }

    // The difference between the group that is furthest out and the one that is furthest in
    public float Unevenness => Mathf.Max(positions) - Mathf.Min(positions);

    // Only for the chosen groups. The others stay where they are.
    public void SetTarget(float target)
    {
        Target = Mathf.Clamp01(target);
        for (int i = 0; i < Groups; i++)
            if (chosen[i]) targets[i] = Target;
    }

    // All groups, for the autopilot. The slider moves along.
    public void SetAll(float target)
    {
        Target = Mathf.Clamp01(target);
        for (int i = 0; i < Groups; i++) targets[i] = Target;
    }

    public void Drop()
    {
        IsDropping = true;
        SetAll(0f);
    }

    public void Release() => IsDropping = false;

    public void Tick(float deltaTime)
    {
        if (IsDropping) SetAll(0f);
        float step = deltaTime * (IsDropping ? 1f / settings.DropTime : settings.Speed * 0.01f);
        for (int i = 0; i < Groups; i++)
            if (CanGoOut || targets[i] < positions[i]) positions[i] = Mathf.MoveTowards(positions[i], targets[i], step);
    }

    // The $ they give back by being out. The middle part of a rod does more than its ends.
    public float Reactivity
    {
        get
        {
            float sum = 0f;
            foreach (float position in positions)
                sum += GetWorth(position);
            return settings.Worth * sum / Groups;
        }
    }

    // The part of what a bank is worth that it gives back when it is this far out
    public static float GetWorth(float position) => position - Mathf.Sin(position * 2f * Mathf.PI) / (2f * Mathf.PI);

    // How much hotter the hottest part of the core is because the groups aren't level. 1 = not.
    public float HotSpot => 1f + settings.UnevenHeat * Mathf.InverseLerp(settings.MostUneven, 1f, Unevenness);
}
