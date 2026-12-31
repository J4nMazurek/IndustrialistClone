using System;
using UnityEngine;

// How damaged a machine is, and its repair. The task of the machine owns it (BuildTask.Damage) and says when a repair is
// possible. By hand it goes on as long as the button is held, and logic can switch it on.
public class Damage
{
    private const float LeastWork = 0.1f;   // a small repair takes at least this part of the time

    private readonly float repairTime;       // seconds, for a machine that is completely gone
    private readonly Func<string> getProblem;
    private readonly Action<float> onRepaired;

    public float Amount { get; private set; }     // 0 to 1
    public bool IsBroken { get; private set; }    // it does nothing until it's repaired
    public float Repaired { get; private set; }   // 0 to 1, how far the repair is
    public bool WantsRepair { get; set; }         // set by logic

    // getProblem says why it can't be repaired now, null = it can. onRepaired gets the damage there was.
    public Damage(float repairTime, Func<string> getProblem, Action<float> onRepaired)
    {
        this.repairTime = repairTime;
        this.getProblem = getProblem;
        this.onRepaired = onRepaired;
    }

    public string RepairProblem => Amount <= 0f ? "Nothing is damaged" : getProblem();
    public bool CanRepair => RepairProblem == null;

    public void Hurt(float amount) => Amount = Mathf.Min(1f, Amount + amount);

    public void Break() => IsBroken = true;

    public void Tick(float deltaTime)
    {
        if (WantsRepair) Repair(deltaTime);
    }

    public void Repair(float deltaTime)
    {
        if (!CanRepair) return;
        Repaired += deltaTime / (repairTime * Mathf.Max(Amount, LeastWork));
        if (Repaired < 1f) return;

        float before = Amount;
        Amount = Repaired = 0f;
        IsBroken = false;
        onRepaired(before);
    }
}
