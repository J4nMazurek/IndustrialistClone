using UnityEngine;

// One of the four main pumps. It gets hot when it runs too fast or has trouble with its bearings,
// and stops by itself when it is too hot. It has to cool down before it can go on.
public class ReactorPump
{
    private const float CanRestartBelow = 0.4f;   // heat

    private readonly ReactorPumpSettings settings;

    public bool IsOn { get; set; }
    public float Target { get; set; } = 0.8f;       // where its slider is
    public float Speed { get; private set; }        // 0 to 1
    public float Heat { get; private set; }         // 0 to 1, at 1 it stops
    public bool IsTripped { get; private set; }     // too hot, or stopped by a fault
    public bool HasTrouble { get; private set; }    // runs hot at any speed until it has been off for a while

    public bool IsHealthy => !IsTripped && !HasTrouble;

    public ReactorPump(ReactorPumpSettings settings) => this.settings = settings;

    public void GiveTrouble() => HasTrouble = true;

    public void Trip() => IsTripped = true;

    public void Tick(float deltaTime, bool hasPower)
    {
        bool isRunning = IsOn && !IsTripped && hasPower;
        float goal = isRunning ? Target : 0f;
        float change = goal > Speed ? settings.SpeedUp : settings.SlowDown;
        Speed = Mathf.MoveTowards(Speed, goal, change * deltaTime);

        float strain = Mathf.InverseLerp(settings.SafeSpeed, 1f, Speed);
        if (HasTrouble) strain = Mathf.Max(strain, Speed);
        Heat += deltaTime * (strain > 0f ? strain / settings.OverheatTime : -1f / settings.CoolTime);
        Heat = Mathf.Clamp01(Heat);

        if (Heat >= 1f) IsTripped = true;
        if (Heat <= 0f && Speed <= 0f) HasTrouble = false;

        // Switching it off and on again is how a player resets it
        if (IsTripped && !IsOn && Heat < CanRestartBelow) IsTripped = false;
    }
}
