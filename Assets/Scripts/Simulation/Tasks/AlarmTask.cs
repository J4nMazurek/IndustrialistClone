using UnityEngine;

// Goes off when a machine around it has lost its power or is broken. It has a small battery of its own,
// or it would be silent exactly when everything goes dark.
public class AlarmTask : BuildTask
{
    public AlarmTaskDefinition Definition { get; }
    public Build Cause { get; private set; }        // the machine with a problem, null = all is well
    public float Reserve { get; private set; }      // seconds it can still sound without power
    public bool IsSounding => Cause != null && (!LacksPower || Reserve > 0f);

    public override BuildStatus Status => LacksPower ? BuildStatus.NoPower : BuildStatus.Working;

    private float nextSearch;   // seconds

    public AlarmTask(Build build, AlarmTaskDefinition definition) : base(build) => Definition = definition;

    public override void Tick(float deltaTime)
    {
        nextSearch -= deltaTime;
        if (nextSearch <= 0f)
        {
            nextSearch = Definition.SearchTime;
            Cause = FindCause();
        }

        if (!LacksPower)
            Reserve = Mathf.Min(Reserve + deltaTime * Definition.ReserveTime / Definition.ChargeTime, Definition.ReserveTime);
        else if (Cause != null)
            Reserve = Mathf.Max(0f, Reserve - deltaTime);
    }

    private Build FindCause()
    {
        if (World == null) return null;

        // The same one for as long as it lasts, so the sign doesn't jump between machines
        if (Cause != null && World.Builds.ContainsKey(Cause.InstanceID) && NeedsHelp(Cause)) return Cause;
        foreach (Build machine in World.Builds.Values)
            if (machine != Build && NeedsHelp(machine) && IsInReach(machine)) return machine;
        return null;
    }

    // A machine that never had power is only being built
    private static bool NeedsHelp(Build machine) => machine.HasLostPower || machine.Task is { IsBroken: true };

    private bool IsInReach(Build machine)
    {
        Vector2 own = Build.Position + (Vector2)Build.Size * 0.5f;
        Vector2 closest = Vector2.Max(machine.Position, Vector2.Min(own, machine.Position + machine.Size));
        return Vector2.Distance(own, closest) <= Definition.Reach;
    }
}
