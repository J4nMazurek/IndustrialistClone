using UnityEngine;

// One building in a PowerGrid, with what the grid has to remember about it during a step.
// Everything called "Left" is in kJ, starts full with every step and goes down.
public class PowerGridNode
{
    // kJ. Less than this counts as nothing, because sums of floats never come out at exactly 0.
    public const float Tiny = 0.0001f;

    public readonly Build Build;
    public readonly PowerDefinition Power;
    public readonly PowerLink[] Links;   // its wires, in the same order as in the building

    // Only worked out when the grid is made
    public float SourceDistance = float.MaxValue;   // metres of wire to the closest generator or battery

    // For the step that is going on
    public float MostPass;       // kJ from others that may go through it in a whole step
    public float PassLeft;       // how much of that is left
    public float ExchangeLeft;   // what may still go in or out of a battery. No limit for a generator.
    public float Charged;        // kJ that went into a battery, negative = out of it
    public bool IsCutOff;        // can't get any more in this step, so it doesn't have to look for it

    // Kept between steps
    public float FullTime;       // seconds it still counts as full

    // What each PowerSearch knows about it. Every search has its own number.
    public readonly PowerWay[] Ways = new PowerWay[PowerSearch.Count];

    // What PowerBlockers knows about it
    public PowerGridNode Blocker;
    public int BlockerRound;

    public PowerGridNode(Build build)
    {
        Build = build;
        Power = build.Definition.Power;
        Links = new PowerLink[build.Wires.Count];
    }

    // kJ it can give right now
    public float CanGive => Mathf.Min(Build.Stored, ExchangeLeft);

    // kJ a battery can take right now
    public float CanStore => Mathf.Min(Power.Capacity - Build.Stored, ExchangeLeft);

    public bool LetsThrough => PassLeft > Tiny;

    // Into a battery, or out of a generator or battery if it's negative
    public void Store(float amount)
    {
        ExchangeLeft -= Mathf.Abs(amount);
        Charged += amount;
        Build.Stored += amount;
    }
}

// What one PowerSearch knows about a building: the way from here to the closest end.
// A round says in which search it was filled in, so nothing has to be cleared before the next one.
public struct PowerWay
{
    public PowerLink Next;        // the first wire of the way, null at the end itself
    public int Round;
    public PowerLink TriedNext;   // the way back while it looks for another one, see PowerSearch.TryFindOtherWay
    public int TriedRound;
}

// One end of a wire: how to get from one building to the next
public class PowerLink
{
    public PowerGridNode To;
    public PowerLink Back;   // the same wire from the other end
    public PowerLine Line;
    public float Sign;       // 1 if To is the wire's B, otherwise -1
}

public class PowerLine
{
    public Wire Wire;
    public float Moved;   // kJ from A to B in this step
}
