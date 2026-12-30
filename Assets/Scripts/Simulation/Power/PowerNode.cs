// One building with wires, and what Electricity has to remember about it.
// All amounts are in kJ and only count for the step that is going on.
public class PowerNode
{
    // Less than this counts as nothing, because sums never come out at exactly 0
    public const double Tiny = 0.0001;

    public readonly Build Build;
    public readonly PowerDefinition Power;
    public readonly PowerLink[] In;    // wires that bring power here
    public readonly PowerLink[] Out;   // wires that take it away

    public double Supply;     // what it can still give itself
    public double Need;       // what it still wants for itself
    public double Taken;      // what it got for itself
    public readonly bool KeepsLeftovers;   // a battery passes power on first, so the last one of a line fills first
    public bool IsInCircle;   // or between two. Power that leaves it can come back.
    public double Given;      // what a battery gave
    public double MostPass;   // from others that may go through it
    public double PassLeft;   // how much of that is left

    public float FullTime;    // seconds it still counts as full, kept between steps

    // For the round of PowerSpreader that is going on
    public int Round;         // the last one that got here
    public int Place;         // in the order that power goes round
    public int NextOut;       // the next wire to follow while that order is worked out
    public double OfferedDirect;   // see PowerLink
    public double OfferedPassing;
    public double Asked;      // by everything it sends power to
    public double Arrived;

    // For PowerBlockers
    public PowerNode Blocker;
    public int BlockerRound;

    private int incoming;     // how many are filled in
    private int outgoing;

    public PowerNode(Build build, int wiresIn, int wiresOut)
    {
        Build = build;
        Power = build.Definition.Power;
        KeepsLeftovers = Power.Role == PowerRole.Battery;
        In = new PowerLink[wiresIn];
        Out = new PowerLink[wiresOut];
    }

    public void AddIn(PowerLink link) => In[incoming++] = link;
    public void AddOut(PowerLink link) => Out[outgoing++] = link;

    public bool HasSupply => Supply > Tiny;
    public bool LetsThrough => PassLeft > Tiny;
}

// One wire. Power only goes from From to To.
public class PowerLink
{
    public readonly Wire Wire;
    public readonly PowerNode From;
    public readonly PowerNode To;
    public double Moved;   // kJ in this step

    // For the round of PowerSpreader that is going on
    public double Direct;    // what From can give itself
    public double Passing;   // at most what others can send through it
    public double Ask;
    public bool IsServed;

    public PowerLink(Wire wire, PowerNode from, PowerNode to)
    {
        Wire = wire;
        From = from;
        To = to;
    }
}
